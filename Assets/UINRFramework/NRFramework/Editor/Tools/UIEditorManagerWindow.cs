#if UNITY_EDITOR
using NRFramework;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;   // xlsx 本质是个 zip，用它手写，省得为导出引一个表格库
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

public class UIEditorManagerWindow : EditorWindow
{

    [System.Serializable]
    public class UIItem
    {
        public string guid;           // 预制体GUID
        public string prefabPath;     // 预制体路径
        public string prefabName;     // 预制体名称
        public string folderPath;     // 文件夹路径（GUI下的相对路径）
        public string fullFolderPath; // 完整文件夹路径
        public int uiLayer;           // UI层级(下标=层级id，对应 UILayerConfig.layers 的顺序)
        public bool isActive = true;  // 是否激活
        public int sortOrder = 0;     // 【已废弃】旧的层内排序值，不是 Canvas 序号。configVersion<1 的文件迁移时丢弃，仅为能反序列化旧 json 而保留
        public bool layerConfirmed = true; // 层级是否已人工确认(false=新扫描自动识别的，进"待确认区")

        // —— Canvas 序号 / 厚度 / 跳转ID ——
        public int order;        // 根 Canvas 的 sortingOrder。本面板占住闭区间 [order, order + thickness]
        public int thickness;    // 镜像预制体上 UIPanelBehaviour.thickness 的值；两边不一致时以预制体为准
        public int jumpId;       // 跳转ID，从 10000 起只增不减。与 order 无关，拖动/改层级/改厚度都不动它

        // 备注：这个界面是干什么的，人话写。Ui_TEST_1 这种名字过两个月自己都想不起来，
        // 策划拿到导出表也只能看懂这一列。跟着 UIConfig.json 走，不进预制体、不进包体。
        public string desc = "";

        // —— 静态体检(扫描时分析预制体，仅供参考；精确 DrawCall 需运行时测) ——
        public int graphicCount;   // 图形总数(Image/Text/RawImage/TMP)
        public int imageCount;     // 图片数
        public int textCount;      // 文本数(含TMP)
        public int maskCount;      // Mask/RectMask2D 数(会打断合批)
        public int materialCount;  // 不同材质数
        public int textureCount;   // 不同纹理/图集数
        public int estBatches;     // 预估批次(粗算，参考用)
        public bool analyzed;      // 是否已体检过
        public int realBatches = -1; // 运行时实测批次(-1=未测)
        public long memBytes;      // 依赖纹理内存(字节，加载后≈占多少RAM)
        public int raycastCount;   // 开了 raycastTarget 的图形数(交互射线开销)
    }

    // 【已不作数据源】层级数据现在统一由 UILayerConfig(SO) + UILayers 提供；
    // 下面这个 enum 仅历史保留，UI 管理器内部已全部改用"下标(int)"，不再引用它。
    // 要增/删/改层级：改 UILayerConfig.asset（没配就是 UILayerConfig.Default() 的 12 层）。
    public enum UILayer
    {
        // ------------------------------------------------------------------第1部分：世界空间UI
        WorldScene = 0,        // 场景UI：地图标记、地面特效
        WorldObject = 1,       // 物体UI：血条、名字、NPC标识
        WorldEffect = 2,       // 特效UI：伤害数字、BUFF图标、交互提示
                               // ------------------------------------------------------------------第2部分：特殊状态
        DragLayer = 3,         // 拖拽（比所有世界UI都低）
                               // ------------------------------------------------------------------第3部分：屏幕空间UI
        MainLayer = 4,         // 主界面HUD
        ScreenLayer = 5,       // 全屏功能界面
                               // ------------------------------------------------------------------第4部分：弹窗交互       
        ModalLayer = 6,        // 模态对话框
        PopLayer = 7,          // 普通弹窗
                               // ------------------------------------------------------------------第5部分：提示引导
        GuideLayer = 8,        // 新手引导
        TopLayer = 9,          // 飘字提示/服务器公告
                               // ------------------------------------------------------------------第6部分：系统通知
        LoadingLayer = 10,     // 加载界面
                               // ------------------------------------------------------------------第7部分：顶级系统
        CursorLayer = 11,      // 鼠标/手势
    }

    /// <summary>
    /// 【已废弃】每层的发号游标。序号改成按「先后顺序 + 厚度」现算之后就不需要记游标了。
    /// 类型留着只为两件事：旧 json 里的这段能正常反序列化，以及存盘时写个空表让旧版本读得动。
    /// </summary>
    [System.Serializable]
    public class UILayerAutoState
    {
        public int layerId;
        public int nextAutoOrder;
    }

    [System.Serializable]
    public class UIConfigData
    {
        // 配置格式版本。0 = 还没有 order 字段的旧文件，读到 0 就走一次迁移。
        // 不能靠"order 是不是 0"来判断：WorldScene 层的 startOrder 本来就是 0，合法的 order 也可能是 0。
        // JsonUtility 对 json 里缺失的字段不赋值，所以旧文件读出来这里一定是 int 默认值 0。
        public int configVersion;

        public List<UIItem> uiItems = new List<UIItem>();
        public List<string> scanPaths = new List<string>();
        public List<UILayerAutoState> layerAutoStates = new List<UILayerAutoState>();
        public int nextJumpId = kFirstJumpId;

        // 【已废弃】导出路径和格式改存 EditorPrefs（见 ExportPrefKey）：绝对路径因机器而异，
        // 写进这个跟着仓库走的 json 只会制造冲突。字段留着让旧 json 能正常反序列化。
        public string csvExportPath = "";
        public int exportFormat;
        public int csvReservedRows = kDefaultCsvReservedRows;
        public int csvReservedCols = kDefaultCsvReservedCols;

        public string exportTime;
        public int totalCount;
    }

    [System.Serializable]
    public class UIPathConfig
    {
        public List<string> uiScanPaths = new List<string>();
    }

    // 数据存储
    private List<UIItem> allUIItems = new List<UIItem>();

    // 按层级分组的数据结构：层级下标(int) -> List<UIItem>
    private Dictionary<int, List<UIItem>> layerItems =
        new Dictionary<int, List<UIItem>>();

    private List<string> customScanPaths = new List<string>();

    // UI状态
    private Vector2 scrollPosition;
    private string searchText = "";
    private bool showOnlyActive = true;
    private int filterLayer = 4;   // 过滤用的层级下标(默认主界面层)；使用处会 Clamp 防越界
    private bool _filterByLayer = false; // false = 显示全部层级，true = 按 filterLayer 过滤
    private bool showSettings = false;
    private bool hideEmptyLayers = false; // 隐藏空层级，列表更聚焦
    private bool _dirty = false;          // 有未保存改动(改层级/激活但没点保存)

    // —— 跳转ID（随 UIConfig.json 存读）——
    private int nextJumpId = kFirstJumpId;

    // —— 左侧页签 ——
    private const int kPageUI = 0;
    private const int kPageExport = 1;
    private const float kTabBarWidth = 124f;
    private const float kTabButtonHeight = 50f;
    private int page = kPageUI;   // 不持久化：下次打开窗口仍停在 UI 页

    // 第一行「界面名」那一列相对行左边的偏移。第二行的跳转ID 靠它对齐，
    // 省得每次调了把手/箭头/开关的宽度还要回头手算这个数。
    private float _nameColumnIndent = 100f;

    // —— 拖动排序状态 ——
    private const string kDragKey = "NRFramework.UIItem";
    private UIItem _dragItem;         // 鼠标在把手上按下的那一行
    private UIItem _dragHoverItem;    // 当前悬停的目标行（只用于画插入提示线）
    private bool _dragHoverValid;     // 目标是否同层

    // —— 导出策划表页 ——
    private string csvExportPath = "";        // 上次导出到哪，下次打开保存面板从这儿起步
    private Vector2 _exportScroll;
    private string _exportSearch = "";

    /// <summary>导出格式。顺序别动：下标直接存进 UIConfig.json。</summary>
    public enum ExportFormat { Csv = 0, Txt = 1, Json = 2, Excel = 3 }
    private ExportFormat exportFormat = ExportFormat.Csv;

    private static readonly string[] kExportFormatNames =
    {
        "CSV（Excel / WPS 直接打开）",
        "TXT（制表符分隔）",
        "JSON（给程序读）",
        "Excel（.xlsx）",
    };

    static string ExtOf(ExportFormat f)
    {
        switch (f)
        {
            case ExportFormat.Txt:   return "txt";
            case ExportFormat.Json:  return "json";
            case ExportFormat.Excel: return "xlsx";
            default:                 return "csv";
        }
    }

    // 【已废弃】原本打算按鲁班格式预留表头行列。后来确定这张表只是「ID ↔ 界面名」的对照，
    // 策划拿去填在自己的表里，什么格式由他们定，这边不需要迁就任何一种表格框架。
    // 字段留着只为旧 json 能正常反序列化。
    private int csvReservedRows = kDefaultCsvReservedRows;
    private int csvReservedCols = kDefaultCsvReservedCols;

    // 标脏 + 刷新标题(*表示有未保存改动)
    void MarkDirty() { _dirty = true; if (this != null) titleContent.text = "UI管理器 *"; }
    void ClearDirty() { _dirty = false; if (this != null) titleContent.text = "UI管理器"; }

    // 展开状态
    private Dictionary<string, bool> layerFoldoutStates = new Dictionary<string, bool>();

    // 列表行里「层级: / 序号 / 厚」这类小列的样式。
    // EditorStyles.label 默认 UpperLeft，而行高被右侧 25px 的操作按钮撑开，文字会顶到行的最上沿，
    // 和垂直居中的层级下拉、输入框错开半行。这里统一改成垂直居中。
    // 懒加载：EditorStyles 只能在 OnGUI 期间访问，不能在字段初始化器里建。
    private GUIStyle _rowTagStyle;
    private GUIStyle RowTagStyle => _rowTagStyle ??=
        new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleRight, fontSize = 13, padding = new RectOffset(0, 4, 0, 0) };

    private GUIStyle _rowValueStyle;
    private GUIStyle RowValueStyle => _rowValueStyle ??=
        new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft, padding = new RectOffset(0, 0, 0, 0) };

    // 跳转ID 和界面名同字号（它俩是一对：名字标识界面，ID 是这个界面给策划的主键），
    // 只压一点透明度，表示只读、不可编辑。
    private GUIStyle _rowIdStyle;
    private GUIStyle RowIdStyle => _rowIdStyle ??= new GUIStyle(EditorStyles.label)
    {
        alignment = TextAnchor.MiddleLeft,
        fontSize = 14,
        normal = { textColor = kJumpIdColor },
    };

    //跳转ID 的专用色。白色时和旁边的路径、统计数字混在一起，调成黄色一眼能挑出来
    private static readonly Color kJumpIdColor = new Color(1f, 0.82f, 0.3f);

    private GUIStyle _rowNameStyle;
    private GUIStyle RowNameStyle => _rowNameStyle ??=
        new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleLeft, fontSize = 14 };

    // 上移/下移的箭头按钮，和行等高的方块，手感和右侧那排操作按钮一致。
    private GUIStyle _stepBtnStyle;
    private GUIStyle StepBtnStyle => _stepBtnStyle ??= new GUIStyle(GUI.skin.button)
    {
        fontSize = 11,
        fixedHeight = kRowCtrlHeight,
        padding = new RectOffset(0, 0, 0, 0),
        alignment = TextAnchor.MiddleCenter,
    };

    // 只读的序号。做成居中的"读数"样式，和旁边可编辑的厚度输入框在视觉上分开。
    private GUIStyle _rowOrderStyle;
    private GUIStyle RowOrderStyle => _rowOrderStyle ??=
        new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 13 };

    // 第二行的完整路径。和跳转ID 同字号 —— 它俩是同一行的同类信息，大小不一致会显得第二行是"附注"。
    private GUIStyle _rowPathStyle;
    private GUIStyle RowPathStyle => _rowPathStyle ??=
        new GUIStyle(EditorStyles.label) { alignment = TextAnchor.MiddleLeft, fontSize = 14 };

    // 右侧体检数据（估/实批次、内存、射线）。EditorStyles.miniLabel 又小又顶着行的上沿，
    // 这里统一成居中、和行等高，让这几列看起来是一组读数而不是散落的小字。
    private GUIStyle _rowStatStyle;
    private GUIStyle RowStatStyle => _rowStatStyle ??=
        new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 12 };

    // —— 统一尺寸 ——
    // EditorStyles.toolbar / toolbarButton 自带 fixedHeight(约 18~21)，不覆盖的话
    // 外面写多大的 GUILayout.Height 都会被它压回去，这就是原来工具栏怎么调都偏矮的原因。
    private const float kToolbarHeight = 34f;
    private const float kRowCtrlHeight = 24f;       // 列表行内控件高（要能装下 13~14 号字）
    private const float kSubRowHeight = 20f;        // 条目第二行（跳转ID + 完整路径）的高度
    private const float kRowButtonSize = 24f;       // 列表行右侧图标按钮
    private const float kBottomButtonHeight = 32f;

    private GUIStyle _toolbarRowStyle;
    private GUIStyle ToolbarRowStyle => _toolbarRowStyle ??=
        new GUIStyle(EditorStyles.toolbar) { fixedHeight = kToolbarHeight };

    private GUIStyle _toolbarBtnStyle;
    private GUIStyle ToolbarBtnStyle => _toolbarBtnStyle ??=
        new GUIStyle(EditorStyles.toolbarButton) { fontSize = 12, fixedHeight = kToolbarHeight };

    private GUIStyle _toolbarDropStyle;
    private GUIStyle ToolbarDropStyle => _toolbarDropStyle ??=
        new GUIStyle(EditorStyles.toolbarDropDown) { fontSize = 12, fixedHeight = kToolbarHeight };

    // 搜索框保持原生高度(约 22)。强行把 fixedHeight 拉到 44 会把它的九宫格背景拉变形、
    // 放大镜图标和文字也会跑到顶边 —— 所以改成在工具栏高度里手动算一个居中的 Rect 来画。
    private const float kSearchFieldHeight = 22f;

    private GUIStyle _searchFieldStyle;
    private GUIStyle SearchFieldStyle => _searchFieldStyle ??= new GUIStyle(EditorStyles.toolbarSearchField)
    {
        fontSize = 12,
        fixedHeight = kSearchFieldHeight,
        alignment = TextAnchor.MiddleLeft,
    };

    private GUIStyle _statBoldStyle;
    private GUIStyle StatBoldStyle => _statBoldStyle ??=
        new GUIStyle(EditorStyles.boldLabel) { fontSize = 12, alignment = TextAnchor.MiddleLeft };

    private GUIStyle _statMiniStyle;
    private GUIStyle StatMiniStyle => _statMiniStyle ??=
        new GUIStyle(EditorStyles.label) { fontSize = 11, alignment = TextAnchor.MiddleLeft };

    private GUIStyle _bigButtonStyle;
    private GUIStyle BigButtonStyle => _bigButtonStyle ??=
        new GUIStyle(GUI.skin.button) { fontSize = 13, fontStyle = FontStyle.Bold };

    // 输入框和下拉框的默认样式自带 fixedHeight(≈18) 且文字靠上，
    // 不覆盖的话给多高的 GUILayout.Height 都只是把控件撑高、文字还贴在顶边。
    private GUIStyle _rowFieldStyle;
    private GUIStyle RowFieldStyle => _rowFieldStyle ??= new GUIStyle(EditorStyles.numberField)
    {
        fontSize = 12,
        fixedHeight = kRowCtrlHeight,
        alignment = TextAnchor.MiddleCenter,
    };

    private GUIStyle _rowPopupStyle;
    private GUIStyle RowPopupStyle => _rowPopupStyle ??= new GUIStyle(EditorStyles.popup)
    {
        fontSize = 12,
        fixedHeight = kRowCtrlHeight,
        alignment = TextAnchor.MiddleLeft,
    };

    // 左侧页签按钮。用 EditorStyles.toolbarButton 之类的小样式会显得很轻，
    // 这是全窗口的主切换入口，做成大块厚按钮。
    private GUIStyle _pageTabStyle;
    private GUIStyle PageTabStyle => _pageTabStyle ??= new GUIStyle(GUI.skin.button)
    {
        fontSize = 15,
        fontStyle = FontStyle.Bold,
        alignment = TextAnchor.MiddleCenter,
    };

    // —— 跳转ID 表页专用样式 ——
    // 这页是拿来「看」的（对着念ID、截图发群里），字比 UI 页大一圈，不跟 UI 页共用样式。
    private GUIStyle _exportTipStyle, _exportHeadStyle, _exportIdStyle, _exportNameStyle, _exportSubStyle, _exportBtnStyle;

    // 不开 richText：说明文字里有 Ui_Xxx_Temp 这类带尖括号的泛型写法，
    // 会被富文本解析器当成未知标签，不同 Unity 版本有的原样显示、有的直接吞掉
    private GUIStyle ExportTipStyle => _exportTipStyle ??= new GUIStyle(EditorStyles.helpBox)
    {
        fontSize = 14,
        wordWrap = true,
        padding = new RectOffset(14, 14, 12, 12),
    };

    private GUIStyle ExportHeadStyle => _exportHeadStyle ??= new GUIStyle(EditorStyles.label)
    {
        fontSize = 14,
        fontStyle = FontStyle.Bold,
        alignment = TextAnchor.MiddleLeft,
        normal = { textColor = new Color(1f, 1f, 1f, 0.7f) },
    };

    private GUIStyle ExportIdStyle => _exportIdStyle ??= new GUIStyle(EditorStyles.label)
    {
        fontSize = 18,
        fontStyle = FontStyle.Bold,
        alignment = TextAnchor.MiddleLeft,
        normal = { textColor = kJumpIdColor },
        focused = { textColor = kJumpIdColor },   // 划选时也保持黄色，不然选中瞬间变白
    };

    private GUIStyle ExportNameStyle => _exportNameStyle ??= new GUIStyle(EditorStyles.label)
    {
        fontSize = 16,
        alignment = TextAnchor.MiddleLeft,
    };

    private GUIStyle ExportSubStyle => _exportSubStyle ??= new GUIStyle(EditorStyles.label)
    {
        fontSize = 14,
        alignment = TextAnchor.MiddleLeft,
        normal = { textColor = new Color(1f, 1f, 1f, 0.6f) },
    };

    private GUIStyle ExportBtnStyle => _exportBtnStyle ??= new GUIStyle(GUI.skin.button)
    {
        fontSize = 14,
        alignment = TextAnchor.MiddleCenter,
    };

    // 输入框必须从 EditorStyles.textField 派生。之前图省事传了个 label 样式进去，
    // 结果边框和底色全没了，看上去就是一行悬空的字，没人知道那儿能输入。
    private GUIStyle _exportFieldStyle;
    private GUIStyle ExportFieldStyle => _exportFieldStyle ??= new GUIStyle(EditorStyles.textField)
    {
        fontSize = 14,
        fixedHeight = 0,   // 清掉烘进样式里的高度，否则 GUILayout.Height 不起作用
        alignment = TextAnchor.MiddleLeft,
        padding = new RectOffset(6, 6, 0, 0),
    };

    // 下拉框。EditorStyles.popup 把高度烘在样式里，不清零 GUILayout.Height 会被忽略
    private GUIStyle _exportPopupStyle;
    private GUIStyle ExportPopupStyle => _exportPopupStyle ??= new GUIStyle(EditorStyles.popup)
    {
        fontSize = 13,
        fixedHeight = 0,
        alignment = TextAnchor.MiddleLeft,
        padding = new RectOffset(8, 18, 0, 0),
    };

    //空输入框里的灰字提示
    private GUIStyle _exportHintStyle;
    private GUIStyle ExportHintStyle => _exportHintStyle ??= new GUIStyle(EditorStyles.label)
    {
        fontSize = 13,
        alignment = TextAnchor.MiddleLeft,
        normal = { textColor = new Color(1f, 1f, 1f, 0.3f) },
    };

    private GUIStyle _exportTitleStyle;
    private GUIStyle ExportTitleStyle => _exportTitleStyle ??= new GUIStyle(EditorStyles.boldLabel)
    {
        fontSize = 16,
        alignment = TextAnchor.MiddleLeft,
    };

    // 拖动把手。原来是个淡到几乎看不见的 ≡，没人知道它能拖。
    // 加上边框底纹 + 提亮，让它看起来像个「抓手」而不是装饰符号。
    private GUIStyle _dragHandleStyle;
    private GUIStyle DragHandleStyle => _dragHandleStyle ??= new GUIStyle(EditorStyles.helpBox)
    {
        alignment = TextAnchor.MiddleCenter,
        fontSize = 13,
        padding = new RectOffset(0, 0, 0, 0),
        normal = { textColor = new Color(1f, 1f, 1f, 0.8f) },
    };

    // 层级标题条。加高是为了让 12 个层级之间有明显分段，不然一长串挤在一起很难扫。
    private const float kLayerHeaderHeight = 36f;

    private GUIStyle _layerHeaderStyle;
    private GUIStyle LayerHeaderStyle => _layerHeaderStyle ??=
        new GUIStyle(EditorStyles.toolbar) { fixedHeight = kLayerHeaderHeight };

    // 层级标题条右侧的小按钮。不能用 toolbarButton：它自带 fixedHeight，会把自己撑成整条标题那么高。
    private GUIStyle _layerBtnStyle;
    private GUIStyle LayerBtnStyle => _layerBtnStyle ??=
        new GUIStyle(GUI.skin.button) { fontSize = 12, fixedHeight = 26f };

    private GUIStyle _layerFoldoutStyle;
    private GUIStyle LayerFoldoutStyle => _layerFoldoutStyle ??= new GUIStyle(EditorStyles.foldout)
    {
        fontSize = 13,
        fontStyle = FontStyle.Bold,
        fixedHeight = kLayerHeaderHeight,
        alignment = TextAnchor.MiddleLeft,
    };

    // 所有层级下标(0..Count-1)：从 UILayerConfig 动态取，支持开发者增/减层
    private IEnumerable<int> allLayers => Enumerable.Range(0, UILayers.Count);

    // 配置文件路径 —— 跟着 EditorSetting.asset 所在目录走（默认 Assets/NRFramework/），
    // 不再写死在 Assets/Resources 下。这三份都是 File.ReadAllText 直读的编辑器数据，不经 Resources.Load，
    // 放在 Resources 里只会被白白打进包体，UIPath.cs 还是个脚本。
    // （只有 UILayerConfig 要被运行时 Resources.Load 读，它在 EditorSetting.ResourcesDir 下，见 NRFrameworkPaths。）
    private static string PATH_CONFIG_FILE => EditorSetting.RootDir + "/path_config.json";
    private static string UI_CONFIG_FILE => EditorSetting.RootDir + "/UIConfig.json";
    private static string UI_PATH_CONSTANTS_FILE => EditorSetting.RootDir + "/UIPath.cs"; // 常量文件路径

    // 排序迁移和待确认状态分开判断，升级 v3 时不能重排已有界面。
    //   0 → 1：只有废弃字段 sortOrder、没有 order 的老配置
    //   1 → 2：层级默认区间加宽（世界层 200、其余 500），v1 时代发出去的号全都落在新区间之外，必须重排
    //   2 → 3：序号改成全自动推导，v2 的文件里可能留着手填造成的空洞，读进来重排一次收干净
    private const int kAutoOrderVersion = 3;
    //   3 → 4：保存后仍保留待确认状态。旧版按“已保存即已确认”显示。
    private const int kPendingLayerVersion = 4;
    private const int kConfigVersion = kPendingLayerVersion;
    // 跳转ID 的起始号。只增不减，删界面也不回收 —— 否则删掉当前最大号后会把同一个号发第二遍。
    private const int kFirstJumpId = 10000;
    private const int kDefaultCsvReservedRows = 3;  // 前 3 行留给表头(鲁班的 ##var/##type/##comment)
    private const int kDefaultCsvReservedCols = 1;  // 第 1 列留给鲁班标记

    [MenuItem("NRFramework/打开 UI 编辑器", false, 20)]
    public static void ShowWindow()
    {
        var window = GetWindow<UIEditorManagerWindow>("UI管理器");
        window.minSize = new Vector2(1200, 700); // 增加宽度以适应更长的路径
        window.QueueDiscovery(); // 已打开时也检查新增，不重新加载 JSON 覆盖未保存的编辑
    }

    private bool _canDiscover;
    private bool _discoveryQueued;
    private bool _projectChanged;

    void OnEnable()
    {
        // 老工程的 UIConfig.json / path_config.json / UIPath.cs / UILayerConfig 还在 Assets/Resources 下，
        // 先搬到 EditorSetting 同目录再读。不搬的话下面 File.Exists(UI_CONFIG_FILE) 查的是新路径、必然落空，
        // 会当成"没有配置"直接重扫一遍，层级、备注、跳转ID 全丢。
        NRFrameworkPaths.MigrateLegacyAssets();

        // 打开窗口时读一次最新层级配置(之后走缓存；改了 SO 需点"刷新层级"才更新，不自动跟)
        UILayers.Reload();

        // 初始化所有层级（确保空层级也能显示）
        InitializeAllLayers();

        // 加载路径配置
        LoadPathConfig();

        LoadExportPrefs();

        _canDiscover = !File.Exists(UI_CONFIG_FILE) || LoadConfig();
        QueueDiscovery();
    }

    // OnEnable、OnFocus 和菜单入口可能在同一帧触发。合并为一次，在窗口就绪后再显示提示。
    void QueueDiscovery()
    {
        if (!_canDiscover || _discoveryQueued) return;
        _discoveryQueued = true;
        EditorApplication.delayCall += DiscoverNewPanels;
    }

    void OnDisable()
    {
        EditorApplication.delayCall -= DiscoverNewPanels;
        _discoveryQueued = false;
    }

    void OnProjectChange()
    {
        _projectChanged = true;
    }

    // 在 Inspector 里直接改了 UIPanelBehaviour 的 Thickness，窗口重新拿到焦点时回读一次。
    // 预制体永远是厚度的权威来源，json 里那份只是镜像。
    void OnFocus()
    {
        if (_discoveryQueued) return; // 刚加载配置时已回读厚度
        if (_projectChanged) QueueDiscovery();
        if (allUIItems == null || allUIItems.Count == 0) { return; }

        if (SyncThicknessFromPrefabs())
        {
            MarkDirty();
            // 厚度在编辑器外面被改了（比如直接在预制体 Inspector 里改）。序号是按厚度算出来的，
            // 所以回读之后必须重排，不然列表上的号和厚度对不上，还会悄悄重叠。
            foreach (int layer in allUIItems.Select(i => i.uiLayer).Distinct().ToList())
            {
                CompactLayer(layer, out _);
            }
            Debug.Log("[NRFramework] 检测到预制体的 Thickness 变了，已回读并重排受影响层级的序号。");
            Repaint();
        }
    }

    // 关窗口时若有未保存改动，提醒保存(防手滑丢层级/激活配置)
    void OnDestroy()
    {
        if (_dirty)
        {
            if (EditorUtility.DisplayDialog("有未保存的改动",
                "UI 列表或配置有改动，是否保存？未确认的界面会保留在待确认区。", "保存", "不保存"))
            {
                SaveConfig();
            }
        }
    }

    void InitializeAllLayers()
    {
        // 确保所有预定义层级都在字典中存在
        foreach (var layer in allLayers)
        {
            if (!layerItems.ContainsKey(layer))
            {
                layerItems[layer] = new List<UIItem>();
            }
        }
    }

    // ===== 手动刷新层级 =====
    // 开发者改完 UILayerConfig(SO：增/减/改层)后点工具栏"🔄 刷新层级"调这里。
    // 规则：重新读 SO → 新增层自动出现；原层级已被删的 UI(层级下标越界) → 移入待确认区让开发者重选，不丢不崩。
    void RefreshLayers()
    {
        UILayers.Reload();                 // 重新读 SO(缓存更新，增/减/改层在此生效)
        int count = UILayers.Count;

        // 层级下标越界 = 它原来的层已被删 → 标记未确认，进待确认区(已经是未确认的不重复计)
        int orphan = 0;
        foreach (var item in allUIItems)
        {
            if ((item.uiLayer < 0 || item.uiLayer >= count) && item.layerConfirmed)
            {
                item.layerConfirmed = false;
                orphan++;
            }
        }

        // 按最新层级重建分组
        layerItems.Clear();
        layerFoldoutStates.Clear();
        InitializeAllLayers();
        foreach (var item in allUIItems) AddItemToLayer(item);
        FilterUIItems();

        if (orphan > 0) MarkDirty();
        Repaint();

        if (orphan > 0)
        {
            ShowNotification(new GUIContent($"⚠ {orphan} 个 UI 的原层级已删除，已移入待确认区"));
            Debug.LogWarning($"[UI管理器] 刷新层级：有 {orphan} 个 UI 的层级已不存在，已移入待确认区，请重新指定层级后【保存】。");
        }
        else
        {
            ShowNotification(new GUIContent("✓ 已按最新层级刷新"));
            Debug.Log($"[UI管理器] 刷新层级完成：当前 {count} 层，无失效项。");
        }
    }

    void LoadPathConfig()
    {
        if (File.Exists(PATH_CONFIG_FILE))
        {
            try
            {
                string json = File.ReadAllText(PATH_CONFIG_FILE);
                UIPathConfig config = JsonUtility.FromJson<UIPathConfig>(json);
                customScanPaths = config?.uiScanPaths ?? new List<string>();
            }
            catch (Exception e)
            {
                customScanPaths = new List<string>();
                Debug.LogWarning($"[UI管理器] 扫描路径读取失败，将尝试使用 UIConfig 中的路径：{e.Message}");
            }
        }
        else
        {
            // 配置默认路径（修改为GUI文件夹）
            customScanPaths = new List<string>
            {
                "Assets/Project/Prefabs/GUI"
            };
            SavePathConfig();
        }
    }

    void SavePathConfig()
    {
        UIPathConfig config = new UIPathConfig { uiScanPaths = customScanPaths };
        string json = JsonUtility.ToJson(config, true);
        string directory = Path.GetDirectoryName(PATH_CONFIG_FILE);
        if (!Directory.Exists(directory))
            Directory.CreateDirectory(directory);

        File.WriteAllText(PATH_CONFIG_FILE, json);
        AssetDatabase.Refresh();
    }

    void OnGUI()
    {
        // 鼠标移动就重绘 —— 否则窗口静止时 tooltip 不会弹(悬停会亮但没提示)
        wantsMouseMove = true;
        if (Event.current.type == EventType.MouseMove) Repaint();

        // 每次拖动位置更新先清掉悬停目标，再由鼠标底下那一行重新认领。
        // 不清的话鼠标移出列表后，最后悬停过的那一行会一直留着插入线。
        if (Event.current.type == EventType.DragUpdated) { _dragHoverItem = null; }

        EditorGUILayout.BeginHorizontal();

        DrawPageTabs();

        EditorGUILayout.BeginVertical();
        switch (page)
        {
            case kPageExport:
                DrawExportPage();
                break;

            default:
                DrawToolbar();
                DrawSettingsPanel();
                DrawStatistics();
                DrawUIList();
                DrawBottomButtons();
                break;
        }
        EditorGUILayout.EndVertical();

        EditorGUILayout.EndHorizontal();
    }

    /// <summary>左侧页签栏。只是切换右边画什么，不保存选中项 —— 下次开窗口照样停在 UI 页。</summary>
    void DrawPageTabs()
    {
        EditorGUILayout.BeginVertical(GUILayout.Width(kTabBarWidth), GUILayout.ExpandHeight(true));
        GUILayout.Space(10);

        DrawPageTabButton(kPageUI, "UI", "扫描、层级、序号、厚度，以及生成路径常量");
        GUILayout.Space(6);
        DrawPageTabButton(kPageExport, "跳转ID 表", "跳转ID ↔ 界面名 的对照表，可导出给策划填跳转");

        GUILayout.FlexibleSpace();
        EditorGUILayout.EndVertical();

        // 两栏之间一条细分隔线
        if (Event.current.type == EventType.Repaint)
        {
            Rect r = GUILayoutUtility.GetLastRect();
            EditorGUI.DrawRect(new Rect(r.xMax - 1, 0, 1, position.height), new Color(0, 0, 0, 0.35f));
        }
    }

    void DrawPageTabButton(int id, string label, string tooltip)
    {
        bool on = page == id;
        Color bg0 = GUI.backgroundColor;
        if (on) GUI.backgroundColor = new Color(0.29f, 0.62f, 1f);

        if (GUILayout.Button(new GUIContent(label, tooltip), PageTabStyle,
                GUILayout.Width(kTabBarWidth - 12), GUILayout.Height(kTabButtonHeight)))
        {
            page = id;
            GUI.FocusControl(null);   // 从输入框切页时先收掉焦点，不然 DelayedIntField 会把值带到新页上
        }

        GUI.backgroundColor = bg0;

        // 选中页左侧加一条高亮竖条，光靠按钮底色在深色皮肤下区分度不够
        if (on && Event.current.type == EventType.Repaint)
        {
            Rect r = GUILayoutUtility.GetLastRect();
            EditorGUI.DrawRect(new Rect(r.x - 4, r.y, 3, r.height), new Color(0.29f, 0.62f, 1f));
        }
    }

    void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(ToolbarRowStyle, GUILayout.Height(kToolbarHeight));

        if (GUILayout.Button(UnityIconsEx.SearchContent("完整扫描"), ToolbarBtnStyle, GUILayout.Width(120), GUILayout.Height(kToolbarHeight)))
        {
            ScanUIComponents();
        }

        // 加载配置按钮"📂 加载配置"
        if (GUILayout.Button(UnityIconsEx.FolderContent("加载配置"), ToolbarBtnStyle, GUILayout.Width(120), GUILayout.Height(kToolbarHeight)))
        {
            if (LoadConfig(true))
            {
                _canDiscover = true;
                QueueDiscovery();
            }
        }

        // 刷新层级按钮"🔄 刷新层级"：改了 UILayerConfig(SO) 后点这个，面板/分组按最新层级重排(手动，不自动跟)
        if (GUILayout.Button(new GUIContent("🔄 刷新层级", "重新读取 UILayerConfig(SO) 的层级配置：\n· 新增的层直接出现\n· 原层级被删的 UI 移入待确认区，请重选层级后【保存】\n（改了 SO 记得点这个，面板不会自动跟）"), ToolbarBtnStyle, GUILayout.Width(120), GUILayout.Height(kToolbarHeight)))
        {
            RefreshLayers();
        }

        // 设置按钮"⚙️ 设置"（开启时高亮蓝底，做出"选中tab"的感觉）
        Color tbg0 = GUI.backgroundColor;
        if (showSettings) GUI.backgroundColor = new Color(0.29f, 0.55f, 0.95f);
        showSettings = GUILayout.Toggle(showSettings, UnityIconsEx.SettingsContent("设置"), ToolbarBtnStyle, GUILayout.Width(100), GUILayout.Height(kToolbarHeight));
        GUI.backgroundColor = tbg0;

        // 搜索框
        GUILayout.Label("搜索:", RowTagStyle, GUILayout.Width(42), GUILayout.Height(kToolbarHeight));

        //先占一格满高的位置，再在里面算一个垂直居中的小 Rect 来画搜索框
        Rect searchSlot = GUILayoutUtility.GetRect(300f, kToolbarHeight, GUILayout.MinWidth(200), GUILayout.MaxWidth(390));
        Rect searchRect = new Rect(searchSlot.x, searchSlot.y + (searchSlot.height - kSearchFieldHeight) * 0.5f,
                                   searchSlot.width, kSearchFieldHeight);
        string newSearchText = EditorGUI.TextField(searchRect, searchText, SearchFieldStyle);
        if (newSearchText != searchText)
        {
            searchText = newSearchText;
            FilterUIItems();
        }

        // 层级过滤
        bool newFilterByLayer = GUILayout.Toggle(_filterByLayer, "层级", ToolbarBtnStyle, GUILayout.Width(54), GUILayout.Height(kToolbarHeight));
        if (newFilterByLayer != _filterByLayer) { _filterByLayer = newFilterByLayer; FilterUIItems(); }
        filterLayer = Mathf.Clamp(filterLayer, 0, Mathf.Max(0, UILayers.Count - 1));
        int newFilterLayer = EditorGUILayout.Popup(filterLayer, LayerDisplayNames(), ToolbarDropStyle, GUILayout.Width(120), GUILayout.Height(kToolbarHeight));
        if (newFilterLayer != filterLayer) { filterLayer = newFilterLayer; if (_filterByLayer) FilterUIItems(); }

        // 显示已激活
        showOnlyActive = GUILayout.Toggle(showOnlyActive, "仅激活", ToolbarBtnStyle, GUILayout.Width(72), GUILayout.Height(kToolbarHeight));

        // 隐藏空层级
        hideEmptyLayers = GUILayout.Toggle(hideEmptyLayers, "隐藏空层", ToolbarBtnStyle, GUILayout.Width(84), GUILayout.Height(kToolbarHeight));

        GUILayout.FlexibleSpace();

        // 快速操作
        if (GUILayout.Button("📋 操作", ToolbarDropStyle, GUILayout.Width(80), GUILayout.Height(kToolbarHeight)))
        {
            GenericMenu menu = new GenericMenu();
            menu.AddItem(new GUIContent("全部激活"), false, () => SetAllActive(true));
            menu.AddItem(new GUIContent("全部禁用"), false, () => SetAllActive(false));
            menu.AddSeparator("");
            // 旧的「自动排序」已移除：它写的是废弃字段 sortOrder（层内 *10、层间 +1000），
            // 和 Canvas 序号完全是两回事，留着只会让人以为点一下就能重排序号。
            menu.AddItem(new GUIContent("重置层级"), false, ResetAllLayers);
            menu.AddSeparator("");
            //menu.AddItem(new GUIContent("导出为CSV"), false, ExportToCSV);
            menu.AddItem(new GUIContent("显示所有层级"), false, () =>
            {
                foreach (var layer in allLayers)
                {
                    string layerKey = $"layer_{layer}";
                    if (!layerFoldoutStates.ContainsKey(layerKey))
                        layerFoldoutStates[layerKey] = true;
                }
                Repaint();
            });
            menu.DropDown(GUILayoutUtility.GetLastRect());
        }

        EditorGUILayout.EndHorizontal();
    }

    void DrawSettingsPanel()
    {
        if (!showSettings) return;

        EditorGUILayout.Space();
        EditorGUILayout.BeginVertical("box");

        EditorGUILayout.LabelField("🔧 扫描路径设置", EditorStyles.boldLabel);

        // 路径列表
        for (int i = 0; i < customScanPaths.Count; i++)
        {
            EditorGUILayout.BeginHorizontal();
            customScanPaths[i] = EditorGUILayout.TextField($"路径 {i + 1}:", customScanPaths[i]);

            //"🗑️"（红色 hover 感：删除用红底）
            Color dbg = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.85f, 0.32f, 0.29f);
            if (GUILayout.Button(UnityIconsEx.Delete, GUILayout.Width(30)))
            {
                customScanPaths.RemoveAt(i);
                GUI.backgroundColor = dbg;
                break;
            }
            GUI.backgroundColor = dbg;
            EditorGUILayout.EndHorizontal();
        }

        // 添加新路径
        if (GUILayout.Button("+ 添加扫描路径", GUILayout.Height(25)))
        {
            customScanPaths.Add("Assets/");
        }

        EditorGUILayout.Space();

        // 路径操作
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("从文件夹选择", GUILayout.Height(25)))
        {
            string path = EditorUtility.OpenFolderPanel("选择UI文件夹", Application.dataPath, "");
            if (!string.IsNullOrEmpty(path))
            {
                // 转换为相对路径
                if (path.StartsWith(Application.dataPath))
                {
                    path = "Assets" + path.Substring(Application.dataPath.Length);
                    if (!customScanPaths.Contains(path))
                        customScanPaths.Add(path);
                }
            }
        }

        if (GUILayout.Button("保存路径设置", GUILayout.Height(25)))
        {
            SavePathConfig();
            QueueDiscovery();
            EditorUtility.DisplayDialog("保存成功", "扫描路径设置已保存", "确定");
        }

        if (GUILayout.Button("恢复默认", GUILayout.Height(25)))
        {
            customScanPaths = new List<string> { "Assets/Project/Prefabs/GUI" };  //自己配置
            SavePathConfig();
            QueueDiscovery();
        }
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();
        EditorGUILayout.Space();
    }

    void DrawStatistics()
    {
        int total = allUIItems.Count;
        int active = allUIItems.Count(i => i.isActive);

        const float statH = 28f;
        EditorGUILayout.BeginHorizontal("box", GUILayout.Height(statH + 6));
        GUILayout.Label("📊", StatBoldStyle, GUILayout.Width(24), GUILayout.Height(statH));
        GUILayout.Label($"总数 {total}", StatBoldStyle, GUILayout.Width(76), GUILayout.Height(statH));

        Color old = GUI.contentColor;
        GUI.contentColor = new Color(0.40f, 0.85f, 0.42f);
        GUILayout.Label($"激活 {active}", StatBoldStyle, GUILayout.Width(76), GUILayout.Height(statH));
        GUI.contentColor = old;

        // 彩色计数 chip：只显示有内容的层级(省得挤)
        foreach (var layer in allLayers)
        {
            int count = layerItems.ContainsKey(layer) ? layerItems[layer].Count : 0;
            if (count == 0) continue;

            Rect dot = GUILayoutUtility.GetRect(11, 11, GUILayout.Width(11), GUILayout.Height(statH));
            dot.height = 11; dot.y += (statH - 11) * 0.5f;
            EditorGUI.DrawRect(dot, LayerColor(layer));

            // chip 可点击 → 直接筛选该层(再点"层级"开关可取消)
            var chip = new GUIContent($"{GetLayerName(layer)} {count}", "点击只看该层级");
            if (GUILayout.Button(chip, StatBoldStyle, GUILayout.Height(statH)))
            {
                _filterByLayer = true; filterLayer = layer; FilterUIItems();
            }
            GUILayout.Space(8);
        }

        // 批次列图例：告诉别的开发者 ~估 / 实 是什么
        GUILayout.Space(12);
        Color lg = GUI.contentColor;
        GUI.contentColor = new Color(1f, 1f, 1f, 0.7f);
        GUILayout.Label("｜ 批次列：", StatMiniStyle, GUILayout.Width(64), GUILayout.Height(statH));
        GUI.contentColor = new Color(0.4f, 0.8f, 0.45f);
        GUILayout.Label("~估=静态预估", StatMiniStyle, GUILayout.Width(86), GUILayout.Height(statH));
        GUI.contentColor = new Color(0.4f, 0.7f, 1f);
        GUILayout.Label("实=实测(点【测】)", StatMiniStyle, GUILayout.Width(116), GUILayout.Height(statH));
        GUI.contentColor = new Color(1f, 1f, 1f, 0.7f);
        GUILayout.Label(new GUIContent("XM=纹理运行内存  射线N=RaycastTarget开启数",
                "XM：纹理加载到内存后约占多少 MB，不是打包体积\n射线N：开着 Raycast Target 的图形数，纯装饰的可以关掉省输入开销"),
            StatMiniStyle, GUILayout.Width(300), GUILayout.Height(statH));
        GUI.contentColor = lg;

        GUILayout.FlexibleSpace();

        // Play 模式下显示当前帧真实总批次(整个 Game 视图)，实测的参考基准
        if (EditorApplication.isPlaying)
        {
            Color pcc = GUI.contentColor;
            GUI.contentColor = new Color(0.4f, 0.7f, 1f);
            GUILayout.Label($"▶ 当前帧总批次 {UnityStats.batches}", StatBoldStyle, GUILayout.Height(statH));
            GUI.contentColor = pcc;
        }
        EditorGUILayout.EndHorizontal();
    }

    void DrawUIList()
    {
        scrollPosition = EditorGUILayout.BeginScrollView(scrollPosition);

        if (allUIItems.Count == 0)
        {
            EditorGUILayout.HelpBox("未找到 UI 预制体，请检查扫描路径和根节点的 UIPanelBehaviour。", MessageType.Info);
        }
        else
        {
            // —— 顶部"待确认层级"区：自动识别、还没人工确认的 UI 单独放这，样式明显区别于真实层级 ——
            // 待确认区独立于正式分组的筛选，避免提示有新增却被当前层级过滤掉。
            DrawPendingSection(allUIItems.Where(it => !it.layerConfirmed).ToList());

            // 遍历所有预定义的层级，确保每个层级都显示
            foreach (var layer in allLayers.OrderBy(l => l))
            {
                string layerKey = $"layer_{layer}";

                // 初始化展开状态
                if (!layerFoldoutStates.ContainsKey(layerKey))
                    layerFoldoutStates[layerKey] = layerItems.ContainsKey(layer) && layerItems[layer].Count > 0;

                // 获取该层级下的UI列表
                List<UIItem> items = null;
                if (layerItems.ContainsKey(layer))
                {
                    items = layerItems[layer];
                }
                else
                {
                    items = new List<UIItem>();
                }

                // 该层级只显示"已确认"的项(待确认的在顶部区)
                var shown = items.Where(i => i.layerConfirmed).ToList();

                // 层级标题 - 显示中文名称、层级值和数量
                int itemCount = shown.Count;

                // 隐藏空层级(勾选后跳过没内容的层)
                if (hideEmptyLayers && itemCount == 0) continue;

                // 本层的 sortingOrder 区间（只读，来自 UILayerConfig）。
                // 和层名拼在同一行文本里 —— 单独右对齐一列的话，视线要在标题和右边缘之间来回跳。
                int hStart = UILayers.StartOrder(layer);
                int hEnd = UILayers.EndOrder(layer);
                int hUsed = shown.Sum(i => Mathf.Max(0, i.thickness) + 1);   //每个界面占 thickness + 1 个号

                string headTip =
                    $"「{GetLayerName(layer)}」的 sortingOrder 区间（在 UILayerConfig 里配置，这里只读）\n" +
                    $"范围：{hStart} ～ {hEnd}，共 {hEnd - hStart + 1} 个号\n" +
                    $"已占用：{hUsed} 个（每个界面占 厚度+1 个号）\n" +
                    $"下一个新界面会拿到：{hStart + hUsed}";

                // 标题栏底纹染上层级主题色(有内容深一点，空层淡一点)，分区感更强
                Color hbg0 = GUI.backgroundColor;
                GUI.backgroundColor = Color.Lerp(Color.white, LayerColor(layer), itemCount > 0 ? 0.55f : 0.18f);
                EditorGUILayout.BeginHorizontal(LayerHeaderStyle, GUILayout.Height(kLayerHeaderHeight));
                GUI.backgroundColor = hbg0;   // 立刻还原，别染到里面的文字/圆点

                // 层级主题色圆点
                Rect gdot = GUILayoutUtility.GetRect(20, kLayerHeaderHeight,
                    GUILayout.Width(20), GUILayout.Height(kLayerHeaderHeight));
                gdot.x += 4; gdot.y += (kLayerHeaderHeight - 14) * 0.5f; gdot.width = 14; gdot.height = 14;
                Color gdc = LayerColor(layer);        // 空层级也用本色，只是调淡提示"暂无内容"
                if (itemCount == 0) gdc.a = 0.4f;
                EditorGUI.DrawRect(gdot, gdc);

                layerFoldoutStates[layerKey] = EditorGUILayout.Foldout(
                    layerFoldoutStates[layerKey],
                    new GUIContent($" {GetLayerName(layer)}  ·  {layer}    —    区间 {hStart} - {hEnd}    ({itemCount})", headTip),
                    true,
                    LayerFoldoutStyle
                );

                GUILayout.FlexibleSpace();

                // 整理：日常用不到（改厚度/调序之后会自动重排），留着是为了修复外部改动留下的烂摊子，
                // 比如直接在预制体 Inspector 里改了厚度、或者手改过 json。
                if (itemCount > 0)
                {
                    if (GUILayout.Button(new GUIContent("整理",
                            $"从预制体重新读一遍厚度，再把「{GetLayerName(layer)}」的序号从 {hStart} 起重排。\n" +
                            $"当前 {itemCount} 个界面共占 {hUsed} 个号。\n" +
                            "正常改厚度、拖动、换层之后会自动重排，这个按钮只在数据被外部改乱时才需要。"),
                            LayerBtnStyle, GUILayout.Width(58)))
                    {
                        //弹窗会让窗口失焦再聚焦，关掉之后 OnFocus 会回读厚度。
                        //所以这里必须先同步厚度再排号，否则排完立刻被回读的新厚度顶掉，号就全错位。
                        SyncThicknessFromPrefabs();
                        CompactLayer(layer);
                    }
                    GUILayout.Space(6);
                }

                // 如果该层级为空，显示提示
                if (itemCount == 0)
                {
                    GUILayout.Label("(空)", EditorStyles.miniLabel, GUILayout.Height(kLayerHeaderHeight));
                }
                GUILayout.Space(6);

                EditorGUILayout.EndHorizontal();

                if (layerFoldoutStates[layerKey] && items != null)
                {
                    EditorGUILayout.BeginVertical("box");

                    // 显示该层级下的所有UI项
                    if (shown.Count == 0)
                    {
                        // 空层级：一行小灰字，别用占地方的 HelpBox
                        Color ec0 = GUI.contentColor;
                        GUI.contentColor = new Color(1f, 1f, 1f, 0.4f);
                        GUILayout.Label("     — 该层暂无 UI —", EditorStyles.miniLabel);
                        GUI.contentColor = ec0;
                    }
                    else
                    {
                        // 同一层按 Canvas 序号升序；未发号的(—)排最后，不要插在中间打断阅读
                        var sortedItems = shown
                            .OrderBy(i => i.order == kUnassignedOrder ? int.MaxValue : i.order)
                            .ThenBy(i => i.prefabName)
                            .ToList();

                        for (int ri = 0; ri < sortedItems.Count; ri++)
                        {
                            DrawUIItem(sortedItems[ri], ri);
                        }
                    }

                    EditorGUILayout.EndVertical();
                }
            }
        }

        EditorGUILayout.EndScrollView();
    }

    void DrawUIItem(UIItem item, int rowIndex = 0)
    {
        // 斑马纹：奇数行底色略深，长列表更好扫读
        Color rbg0 = GUI.backgroundColor;
        if (rowIndex % 2 == 1) GUI.backgroundColor = new Color(0.86f, 0.87f, 0.9f);
        // 一个条目占两行：第一行是会动手改的（层级 / 序号 / 厚度）和体检数据，
        // 第二行是只读的跳转ID 和完整路径。挤在一行里路径永远被压到放不下。
        Rect rowRect = EditorGUILayout.BeginVertical("box");
        GUI.backgroundColor = rbg0;

        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(10);   // 给左侧 6px 色条留位置

        // 拖动把手。只让这一小块可拖，不做整行可拖 —— 整行可拖会和层级下拉、厚度输入框、右侧按钮抢鼠标。
        GUILayout.Label(new GUIContent(string.Empty,
                "按住这里拖动排序：松开在同层的另一行上＝插到它前面，本层序号会自动重排\n不能跨层拖动，换层请用右边的层级下拉框"),
            DragHandleStyle, GUILayout.Width(18), GUILayout.Height(kRowCtrlHeight));
        Rect handleRect = GUILayoutUtility.GetLastRect();
        EditorGUIUtility.AddCursorRect(handleRect, MouseCursor.Pan);

        // 抓手的三道横杠手工画：≡ / ⣿ 这类字符在编辑器字体里不一定有字形，画出来是空白
        if (Event.current.type == EventType.Repaint)
        {
            Color grip = new Color(1f, 1f, 1f, 0.55f);
            float gw = 10f;
            float gx = handleRect.x + (handleRect.width - gw) * 0.5f;
            float gcy = handleRect.y + handleRect.height * 0.5f;
            for (int k = -1; k <= 1; k++)
            {
                EditorGUI.DrawRect(new Rect(gx, gcy + k * 4f - 1f, gw, 2f), grip);
            }
        }

        // 上移 / 下移一格。拖动适合大跨度调整，挪一格还要瞄准落点太费劲了。
        // 左右并排而不是上下叠放：叠起来每个只有半行高，点都点不准。
        if (GUILayout.Button(new GUIContent("▲", "在本层内上移一格（序号会自动重排）"),
                StepBtnStyle, GUILayout.Width(kRowCtrlHeight), GUILayout.Height(kRowCtrlHeight)))
        {
            MoveItemByStep(item, -1);
        }
        if (GUILayout.Button(new GUIContent("▼", "在本层内下移一格（序号会自动重排）"),
                StepBtnStyle, GUILayout.Width(kRowCtrlHeight), GUILayout.Height(kRowCtrlHeight)))
        {
            MoveItemByStep(item, 1);
        }

        // 激活开关
        bool newActive = EditorGUILayout.Toggle(item.isActive, GUILayout.Width(22), GUILayout.Height(kRowCtrlHeight));
        if (newActive != item.isActive)
        {
            item.isActive = newActive;
            MarkDirty();
        }

        // 禁用项整行置灰(一眼看出哪些被关掉)，末尾还原
        Color rowColor0 = GUI.color;
        if (!item.isActive) GUI.color = new Color(1f, 1f, 1f, 0.45f);

        // 预制体名称（可点击）
        GUIContent nameContent = new GUIContent(item.prefabName,
            $"\n     层级: {GetLayerName(item.uiLayer)}" +
            $"\n     序号: {(item.order == kUnassignedOrder ? "未发号" : item.order.ToString())}  厚度: {item.thickness}" +
            $"\n     跳转ID: {item.jumpId}" +
            $"\n     完整路径:      {item.prefabPath}");

        if (GUILayout.Button(nameContent, RowNameStyle, GUILayout.Width(140), GUILayout.Height(kRowCtrlHeight)))
        {
            OpenPrefab(item.prefabPath);
        }

        //记下界面名这一列的左边界，第二行的 ID 要对齐到这里。
        //只在 Repaint 取：Layout 阶段拿到的 Rect 还是空的。所有行布局一致，缓存一个值就够。
        if (Event.current.type == EventType.Repaint)
        {
            _nameColumnIndent = GUILayoutUtility.GetLastRect().x - rowRect.x;
        }

        // 待确认项：一个绿色 ✓ 按钮，点了就确认(移出待确认区)
        if (!item.layerConfirmed)
        {
            Color cb = GUI.backgroundColor;
            GUI.backgroundColor = new Color(0.30f, 0.70f, 0.38f);
            if (GUILayout.Button(new GUIContent("✓", "确认该层级(自动识别的，确认后移入正式层级分组)"),
                    GUILayout.Width(28), GUILayout.Height(kRowCtrlHeight)))
            {
                item.layerConfirmed = true;
                MarkDirty();
            }
            GUI.backgroundColor = cb;
        }

        // 层级选择 - 这里会触发重新分组
        float lineH = kRowCtrlHeight;
        GUILayout.Label("层级:", RowTagStyle, GUILayout.Width(40), GUILayout.Height(lineH));
        int oldLayer = item.uiLayer;
        Color lbg0 = GUI.backgroundColor;
        GUI.backgroundColor = Color.Lerp(Color.white, LayerColor(item.uiLayer), 0.35f);  // 下拉染层级色，和左侧色条呼应
        int newLayer = EditorGUILayout.Popup(item.uiLayer, LayerDisplayNames(), RowPopupStyle, GUILayout.Width(106), GUILayout.Height(lineH));
        GUI.backgroundColor = lbg0;
        if (newLayer != oldLayer)
        {
            item.uiLayer = newLayer;
            item.layerConfirmed = true;   // 手动选了层级 = 确认，移出待确认区
            // 层级改变，重新分组
            UpdateItemLayer(item, oldLayer, newLayer);
            MarkDirty();
        }

        // Canvas 序号 + 厚度。越出本层 order 区间的整段标红——这类项不会生成常量。
        int lStart = UILayers.StartOrder(item.uiLayer);
        int lEnd = UILayers.EndOrder(item.uiLayer);
        bool outOfRange = IsOrderOutOfRange(item);
        UIItem overlap = OverlapPartner(item);
        Color oc0 = GUI.contentColor;
        if (outOfRange || overlap != null) GUI.contentColor = new Color(0.95f, 0.35f, 0.32f);

        string occupied = item.order == kUnassignedOrder ? "未发号"
                        : item.thickness > 0 ? $"{item.order} - {item.order + item.thickness}"
                        : item.order.ToString();

        GUIContent orderTip = new GUIContent("序号:",
            outOfRange
                ? $"⚠ 超出本层区间 [{lStart}, {lEnd}]，生成路径常量时会跳过这一项"
                : overlap != null
                ? $"⚠ 和「{overlap.prefabName}」抢号：本面板占 [{item.order}, {item.order + item.thickness}]，" +
                  $"它占 [{overlap.order}, {overlap.order + overlap.thickness}]\n" +
                  "两个界面用同一批 sortingOrder，运行时谁盖谁不确定。\n" +
                  "点层级标题右边的【整理】重排本层。"
                : $"根 Canvas 的 sortingOrder，本面板占用 [{item.order}, {item.order + item.thickness}]，" +
                  $"本层区间 [{lStart}, {lEnd}]\n" +
                  "序号是算出来的，不用手填：本层从区间起点开始挨个排，每个界面占 厚度+1 个号。\n" +
                  "要改上下关系用左边的 ▲▼ 或拖动把手；要给界面内部留号就改厚度。");
        GUILayout.Label(orderTip, RowTagStyle, GUILayout.Width(40), GUILayout.Height(lineH));

        //只读。序号由「先后顺序 + 厚度」推导，手填会反过来破坏这个推导
        GUILayout.Label(new GUIContent(occupied, orderTip.tooltip), RowOrderStyle,
            GUILayout.Width(74), GUILayout.Height(lineH));

        GUILayout.Space(8);

        GUIContent thickTip = new GUIContent("厚度:",
            "本面板在序号之上额外预留几个 sortingOrder 给内部使用，0 = 只占序号自己。\n" +
            "这个值存在预制体根节点的 UIPanelBehaviour 上，在这里改会直接写回预制体。\n" +
            "加厚如果压到后面的界面，那一串会自动顺延");
        GUILayout.Label(thickTip, RowTagStyle, GUILayout.Width(40), GUILayout.Height(lineH));

        int typedThickness = EditorGUILayout.DelayedIntField(item.thickness, RowFieldStyle, GUILayout.Width(44), GUILayout.Height(lineH));
        if (typedThickness != item.thickness)
        {
            SetThicknessByHand(item, typedThickness);
        }

        GUI.contentColor = oc0;

        GUILayout.Space(10);
        DrawNoteField(item, lineH);

        // 右边的体检数据和操作按钮整体靠右，中间留白，和第二行的路径各占一条视线
        GUILayout.FlexibleSpace();

        // 批次小标：估(静态) + 实(运行时)，红绿灯着色，悬停看构成
        if (item.analyzed)
        {
            string tip = $"静态预估(参考,精确需运行时测)\n" +
                         $"图形 {item.graphicCount}(图片{item.imageCount}/文本{item.textCount})\n" +
                         $"材质 {item.materialCount} · 纹理/图集 {item.textureCount} · Mask {item.maskCount}\n" +
                         $"预估批次 ≈ {item.estBatches}" +
                         (item.realBatches >= 0 ? $"\n运行时实测 = {item.realBatches}" : "\n(实测:Play模式下点【测】)");
            Color bc0 = GUI.contentColor;
            GUI.contentColor = EstBatchColor(item.estBatches);
            GUILayout.Label(new GUIContent($"~估{item.estBatches}", tip), RowStatStyle,
                GUILayout.Width(52), GUILayout.Height(kRowCtrlHeight));
            if (item.realBatches >= 0)
            {
                GUI.contentColor = EstBatchColor(item.realBatches);
                GUILayout.Label(new GUIContent($"实{item.realBatches}", tip), RowStatStyle,
                    GUILayout.Width(46), GUILayout.Height(kRowCtrlHeight));
            }
            else
            {
                GUI.contentColor = new Color(1f, 1f, 1f, 0.4f);
                GUILayout.Label(new GUIContent("实?", "Play模式下点右侧【测】实测"), RowStatStyle,
                    GUILayout.Width(46), GUILayout.Height(kRowCtrlHeight));
            }
            GUI.contentColor = bc0;
        }
        else
        {
            //宽度 = 估(52) + 实(46)，没体检过的行也占住同样的两列，右边的内存/射线才不会左右跳
            GUILayout.Label(new GUIContent("未测", "点【完整扫描】做静态体检"), RowStatStyle,
                GUILayout.Width(98), GUILayout.Height(kRowCtrlHeight));
        }

        // 内存(纹理) + 射线目标
        if (item.analyzed)
        {
            float mb = item.memBytes / 1048576f;
            Color mc0 = GUI.contentColor;
            GUI.contentColor = mb < 2f ? new Color(0.4f, 0.8f, 0.45f) : mb < 6f ? new Color(0.95f, 0.7f, 0.2f) : new Color(0.9f, 0.35f, 0.3f);
            GUILayout.Label(new GUIContent($"{mb:0.0}M",
                    $"纹理运行内存 ≈ {mb:0.00} MB\n加载到内存(RAM)后占用，纹理为主，不用build\n注意：这是【运行内存】，不是打包磁盘体积；共享图集会各行重复计，别直接相加\n想降内存靠：压缩格式/降分辨率/关Mipmap(打图集主要降的是批次)"),
                RowStatStyle, GUILayout.Width(52), GUILayout.Height(kRowCtrlHeight));
            GUI.contentColor = item.raycastCount <= 8 ? new Color(0.4f, 0.8f, 0.45f) : item.raycastCount <= 20 ? new Color(0.95f, 0.7f, 0.2f) : new Color(0.9f, 0.35f, 0.3f);
            GUILayout.Label(new GUIContent($"射线{item.raycastCount}",
                    $"raycastTarget 处于【开启】状态的图形数：{item.raycastCount}\n纯装饰/不需要接收点击的，把 Image/Text 的 Raycast Target 取消勾选即可省输入射线开销"),
                RowStatStyle, GUILayout.Width(58), GUILayout.Height(kRowCtrlHeight));
            GUI.contentColor = mc0;
        }

        // 操作按钮
        EditorGUILayout.BeginHorizontal(GUILayout.Width(kRowButtonSize * 4 + 12));

        // 实测批次 "测"(Play模式下有效)
        Color mb0 = GUI.backgroundColor;
        if (EditorApplication.isPlaying) GUI.backgroundColor = new Color(0.29f, 0.55f, 0.95f);
        if (GUILayout.Button(new GUIContent("测", "运行(Play)模式下实测该界面真实批次"), GUILayout.Width(kRowButtonSize), GUILayout.Height(kRowButtonSize)))
        {
            StartMeasureBatches(item);
        }
        GUI.backgroundColor = mb0;



        // 在系统文件夹中定位 "📁"
        var cFolder = new GUIContent(UnityIconsEx.Folder) { tooltip = "在系统文件夹中定位该预制体" };
        if (GUILayout.Button(cFolder, GUILayout.Width(kRowButtonSize), GUILayout.Height(kRowButtonSize)))
        {
            EditorUtility.RevealInFinder(item.prefabPath);
        }

        // 打开预制体编辑 "🔍"
        var cPrefab = new GUIContent(UnityIconsEx.Prefab) { tooltip = "打开预制体(进入编辑模式)" };
        if (GUILayout.Button(cPrefab, GUILayout.Width(kRowButtonSize), GUILayout.Height(kRowButtonSize)))
        {
            AssetDatabase.OpenAsset(AssetDatabase.LoadAssetAtPath<GameObject>(item.prefabPath));
        }

        // 在 Project 中选中定位 "📦"
        var cInfo = new GUIContent(UnityIconsEx.Info) { tooltip = "在 Project 窗口中选中并高亮" };
        if (GUILayout.Button(cInfo, GUILayout.Width(kRowButtonSize), GUILayout.Height(kRowButtonSize)))
        {
            OpenPrefab(item.prefabPath);
        }

        EditorGUILayout.EndHorizontal();   // 操作按钮组

        EditorGUILayout.EndHorizontal();   // 第一行

        // —— 第二行：只读信息。跳转ID 是策划表的主键，界面怎么挪都不变；路径可划选复制 ——
        EditorGUILayout.BeginHorizontal();
        GUILayout.Space(_nameColumnIndent);   // 和第一行的界面名左对齐（宽度实测得来，见上面）
        //黄色走 contentColor 而不是只靠样式：样式里的 normal.textColor 在某些皮肤/状态下会被
        //控件自己的默认色盖掉，contentColor 是乘在最终绘制上的，一定生效
        Color ic = GUI.contentColor;
        GUI.contentColor = kJumpIdColor;
        GUILayout.Label(new GUIContent($"ID: {item.jumpId}",
                "跳转ID，导出给策划的表里当主键。\n从 10000 起只增不减：拖动、改序号、改厚度、换层级都不会动它，\n删掉界面这个号也不回收，避免下一个新界面拿到同一个号"),
            RowIdStyle, GUILayout.Width(140), GUILayout.Height(kSubRowHeight));
        GUI.contentColor = ic;
        //ID 这一格占满第一行界面名那一列的宽度，后面的路径就正好起在「层级:」下面，两行对得上

        Color pc = GUI.contentColor;
        GUI.contentColor = new Color(0.45f, 0.68f, 1f);   // 淡蓝，像可复制的链接
        EditorGUILayout.SelectableLabel(item.prefabPath, RowPathStyle,
            GUILayout.Height(kSubRowHeight), GUILayout.ExpandWidth(true));
        GUI.contentColor = pc;
        EditorGUILayout.EndHorizontal();

        EditorGUILayout.EndVertical();

        GUI.color = rowColor0;   // 还原禁用置灰的整行 tint

        // 左侧色条：已确认=层级色；待确认=橙色警示
        if (Event.current.type == EventType.Repaint)
        {
            Color stripe = item.layerConfirmed ? LayerColor(item.uiLayer) : new Color(0.95f, 0.6f, 0.15f);
            EditorGUI.DrawRect(new Rect(rowRect.x + 2, rowRect.y + 1, 6, rowRect.height - 2), stripe);
        }

        HandleRowDrag(item, rowRect, handleRect);
    }

    /// <summary>
    /// 行的拖动排序。拖 A 放到 B 上 = 把 A 插到 B 的位置，B 及其后面连续的一串整体顺延。
    /// 只改 order，不碰 thickness，也不写预制体。
    /// </summary>
    void HandleRowDrag(UIItem item, Rect rowRect, Rect handleRect)
    {
        Event e = Event.current;

        switch (e.type)
        {
            case EventType.MouseDown:
                // 只记一下按在谁的把手上。真正起拖要等鼠标动起来，
                // 否则在把手上单纯点一下也会被当成拖动，拖出一个空的 DragAndDrop。
                if (e.button == 0 && handleRect.Contains(e.mousePosition)) { _dragItem = item; }
                break;

            case EventType.MouseUp:
                _dragItem = null;
                break;

            case EventType.MouseDrag:
                if (_dragItem != item) { break; }
                DragAndDrop.PrepareStartDrag();
                DragAndDrop.objectReferences = new UnityEngine.Object[0];   // 不赋值 StartDrag 不会生效
                DragAndDrop.SetGenericData(kDragKey, item);
                DragAndDrop.StartDrag(item.prefabName);
                e.Use();
                break;

            case EventType.DragUpdated:
            case EventType.DragPerform:
            {
                if (!rowRect.Contains(e.mousePosition)) { break; }

                UIItem src = DragAndDrop.GetGenericData(kDragKey) as UIItem;
                if (src == null || src == item) { break; }

                bool sameLayer = src.uiLayer == item.uiLayer;
                DragAndDrop.visualMode = sameLayer ? DragAndDropVisualMode.Move : DragAndDropVisualMode.Rejected;
                _dragHoverItem = item;
                _dragHoverValid = sameLayer;

                if (e.type == EventType.DragPerform)
                {
                    DragAndDrop.AcceptDrag();
                    _dragItem = null;
                    _dragHoverItem = null;

                    if (!sameLayer)
                    {
                        ShowNotification(new GUIContent("⚠ 不能跨层拖动"));
                        Debug.LogWarning($"[NRFramework] 「{src.prefabName}」在{GetLayerName(src.uiLayer)}、" +
                                         $"「{item.prefabName}」在{GetLayerName(item.uiLayer)}，" +
                                         $"拖动只能在同一层内调整序号。要换层请用这一行的层级下拉框，换层会自动重发序号。");
                    }
                    else
                    {
                        MoveItemBefore(src, item);
                    }
                    Repaint();
                }
                e.Use();
                break;
            }

            case EventType.DragExited:
                _dragItem = null;
                _dragHoverItem = null;
                break;

            case EventType.Repaint:
                // 目标行顶部画一条插入线：蓝=可以放，红=跨层会被拒
                if (_dragHoverItem == item && _dragItem != null)
                {
                    EditorGUI.DrawRect(new Rect(rowRect.x, rowRect.y - 1, rowRect.width, 2f),
                        _dragHoverValid ? new Color(0.29f, 0.62f, 1f) : new Color(0.90f, 0.35f, 0.30f));
                }
                break;
        }
    }

    // 顶部"待确认层级"独立模块：常驻、高标题、大字，带边框，和下面层级明显分开。
    void DrawPendingSection(List<UIItem> pending)
    {
        bool has = pending.Count > 0;
        Color mark = has ? new Color(0.95f, 0.60f, 0.15f)    // 橙:有待确认
                         : new Color(0.40f, 0.70f, 0.45f);   // 绿:一切就绪

        EditorGUILayout.Space(4);
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);   // 外框 → 独立模块感

        // 高标题条(~42px) + 大字
        Rect head = GUILayoutUtility.GetRect(0, 42, GUILayout.ExpandWidth(true));
        EditorGUI.DrawRect(head, new Color(mark.r, mark.g, mark.b, 0.16f));                 // 淡色底
        EditorGUI.DrawRect(new Rect(head.x, head.y, 4, head.height), mark);                 // 左侧粗色条
        EditorGUI.DrawRect(new Rect(head.x + 16, head.y + head.height / 2 - 5, 10, 10), mark); // 圆点

        var titleStyle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 15, alignment = TextAnchor.MiddleLeft };
        var subStyle = new GUIStyle(EditorStyles.label) { fontSize = 12, alignment = TextAnchor.MiddleLeft, wordWrap = false };
        titleStyle.normal.textColor = mark;

        string title = has ? $"⚠  待确认层级（{pending.Count}）" : "✓  待确认层级（0）";
        string sub = has ? "自动识别的层级，请核对后点 ✓ 或改下拉确认"
                         : "打开时自动检查新增界面。需要更新全部体检数据时，点【完整扫描】";
        GUI.Label(new Rect(head.x + 36, head.y + 4, head.width - 44, 20), title, titleStyle);
        Color sc0 = GUI.contentColor; GUI.contentColor = new Color(1f, 1f, 1f, 0.75f);
        GUI.Label(new Rect(head.x + 36, head.y + 22, head.width - 44, 18), sub, subStyle);
        GUI.contentColor = sc0;

        if (has)
        {
            for (int i = 0; i < pending.Count; i++) DrawUIItem(pending[i], i);
        }

        EditorGUILayout.EndVertical();
        EditorGUILayout.Space(12);   // 和下面层级列表明显拉开距离
    }

    void UpdateItemLayer(UIItem item, int oldLayer, int newLayer)
    {
        // 从旧层级移除
        if (layerItems.ContainsKey(oldLayer))
        {
            layerItems[oldLayer].Remove(item);
        }

        // 添加到新层级（确保新层级存在）
        if (!layerItems.ContainsKey(newLayer))
        {
            layerItems[newLayer] = new List<UIItem>();
        }

        layerItems[newLayer].Add(item);

        // 换层后旧 order 属于【旧层】的区间，在新层里必定越界，必须重发一个：接在新层末尾。
        // 调用方已经先把 item.uiLayer 改成 newLayer 了，这里直接按新层算。
        item.order = kUnassignedOrder;
        item.order = AppendToLayerEnd(item);

        // 旧层让出来的号要收回去，新层也顺手排一遍
        CompactLayer(oldLayer);
        CompactLayer(newLayer);

        // 确保层级展开状态存在
        string layerKey = $"layer_{newLayer}";
        if (!layerFoldoutStates.ContainsKey(layerKey))
            layerFoldoutStates[layerKey] = true;

        // 更新显示
        Repaint();
    }

    void OpenPrefab(string prefabPath)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
        if (prefab != null)
        {
            Selection.activeObject = prefab;
            EditorGUIUtility.PingObject(prefab);
        }
    }

    void DrawBottomButtons()
    {
        EditorGUILayout.Space(10);
        EditorGUILayout.BeginHorizontal();

        GUILayout.FlexibleSpace();

        Color oldBg = GUI.backgroundColor;

        // 保存按钮"💾 保存配置"（绿色主色）
        GUI.backgroundColor = new Color(0.30f, 0.70f, 0.38f);
        if (GUILayout.Button(UnityIconsEx.SaveContent("保存配置"), BigButtonStyle,
                GUILayout.Width(170), GUILayout.Height(kBottomButtonHeight)))
        {
            SaveConfig();
            ShowNotification(new GUIContent("💾 已保存 UI 配置"));
        }

        GUILayout.Space(14);

        // 生成路径常量按钮 "🚀 生成路径常量"（蓝色强调）
        GUI.backgroundColor = new Color(0.29f, 0.55f, 0.95f);
        if (GUILayout.Button(UnityIconsEx.StarContent("生成路径常量"), BigButtonStyle,
                GUILayout.Width(200), GUILayout.Height(kBottomButtonHeight)))
        {
            GenerateUIPathConstants();
        }

        GUI.backgroundColor = oldBg;
        GUILayout.FlexibleSpace();

        EditorGUILayout.EndHorizontal();
    }

    IEnumerable<string> FindPrefabGuids()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string folder in customScanPaths)
        {
            if (string.IsNullOrWhiteSpace(folder)) continue;
            string path = folder.Replace('\\', '/').TrimEnd('/');
            if (!AssetDatabase.IsValidFolder(path)) continue;
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { path }))
                if (seen.Add(guid)) yield return guid;
        }
    }

    // 自动检查和完整扫描共用运行时的根节点规则。挂错位置的提示留给手动扫描。
    static UIPanelBehaviour LoadPanel(string path, bool warn)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) return null;

        var panel = prefab.GetComponent<UIPanelBehaviour>();
        if (panel == null)
        {
            if (warn && prefab.GetComponentInChildren<UIPanelBehaviour>(true) != null)
                Debug.LogWarning($"[NRFramework] {path} 的 UIPanelBehaviour 必须挂在根节点上，已跳过。");
            return null;
        }
        return prefab.GetComponentInChildren<RectTransform>(true) != null ? panel : null;
    }

    UIItem CreatePendingItem(string guid, string path, UIPanelBehaviour panel)
    {
        ComputeFolderPaths(path, out string folder, out string fullFolder);
        var item = new UIItem
        {
            guid = guid,
            prefabPath = path,
            prefabName = Path.GetFileNameWithoutExtension(path),
            folderPath = folder,
            fullFolderPath = fullFolder,
            uiLayer = DetectUILayer(panel.gameObject, path),
            thickness = Mathf.Max(0, panel.thickness),
            order = kUnassignedOrder,
            layerConfirmed = false
        };
        AnalyzeUIStat(item, panel.gameObject);
        return item;
    }

    void DiscoverNewPanels()
    {
        _discoveryQueued = false;
        if (!_canDiscover) return;
        _projectChanged = false;

        // 只追加。改名按 GUID 排除，旧配置缺 GUID 或原路径重建时由完整扫描协调。
        var knownGuids = new HashSet<string>(allUIItems.Select(i => i.guid), StringComparer.OrdinalIgnoreCase);
        var knownPaths = new HashSet<string>(allUIItems.Select(i => i.prefabPath), StringComparer.OrdinalIgnoreCase);
        var added = new List<UIItem>();
        foreach (string guid in FindPrefabGuids())
        {
            if (knownGuids.Contains(guid)) continue;
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (string.IsNullOrEmpty(path) || knownPaths.Contains(path)) continue;

            try
            {
                var panel = LoadPanel(path, false);
                if (panel != null) added.Add(CreatePendingItem(guid, path, panel));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"[UI管理器] 已跳过无法检查的预制体 {path}：{e.Message}");
            }
        }
        if (added.Count == 0) return;

        allUIItems.AddRange(added);
        AssignPendingOrders();
        AssignMissingJumpIds();
        scrollPosition.y = 0;
        FilterUIItems();
        ShowNotification(new GUIContent($"发现 {added.Count} 个新的 UI 预制体，已加入待确认层级"));
    }

    void ScanUIComponents()
    {
        var scannedItems = new List<UIItem>();
        var guids = FindPrefabGuids().ToList();
        if (guids.Count == 0 && allUIItems.Count > 0 &&
            !EditorUtility.DisplayDialog("未找到预制体", "扫描路径下没有预制体。继续会清空并保存 UI 列表。", "清空", "取消"))
            return;
        var scannedGuids = new HashSet<string>(guids, StringComparer.OrdinalIgnoreCase);
        int newCount = 0;

        // 老预制体改名后，原路径可能被另一个新预制体占用。同一份配置不能按 GUID 和路径各匹配一次。
        var existingItemsByGuid = new Dictionary<string, UIItem>(StringComparer.OrdinalIgnoreCase);
        var existingItemsByPath = new Dictionary<string, UIItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in allUIItems)
        {
            if (scannedGuids.Contains(item.guid))
            {
                if (!existingItemsByGuid.ContainsKey(item.guid)) existingItemsByGuid.Add(item.guid, item);
            }
            else if (!string.IsNullOrEmpty(item.prefabPath) && !existingItemsByPath.ContainsKey(item.prefabPath))
            {
                existingItemsByPath.Add(item.prefabPath, item);
            }
        }

        try
        {
            for (int i = 0; i < guids.Count; i++)
            {
                string guid = guids[i];
                string path = AssetDatabase.GUIDToAssetPath(guid);
                EditorUtility.DisplayProgressBar("扫描 UI 预制体",
                    $"({i + 1}/{guids.Count})  {Path.GetFileName(path)}", (i + 1f) / guids.Count);

                var panel = LoadPanel(path, true);
                if (panel == null) continue;

                if (existingItemsByGuid.TryGetValue(guid, out var item) ||
                    existingItemsByPath.TryGetValue(path, out item))
                {
                    // 同步路径后再分析，确保纹理依赖取自改名后的预制体。
                    item.guid = guid;
                    item.prefabPath = path;
                    item.prefabName = Path.GetFileNameWithoutExtension(path);
                    ComputeFolderPaths(path, out item.folderPath, out item.fullFolderPath);
                    AnalyzeUIStat(item, panel.gameObject);
                }
                else
                {
                    item = CreatePendingItem(guid, path, panel);
                    newCount++;
                }
                scannedItems.Add(item);
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        allUIItems = scannedItems;
        layerItems.Clear();
        layerFoldoutStates.Clear();
        InitializeAllLayers();
        NormalizeAfterLoad(kConfigVersion);
        FilterUIItems();
        Debug.Log($"扫描完成，找到 {allUIItems.Count} 个UI预制体（新发现 {newCount} 个）");

        SaveConfig();

        EditorUtility.DisplayDialog("扫描完成",
            $"共找到 {allUIItems.Count} 个 UI 预制体\n" +
            $"其中新发现 {newCount} 个\n\n" +
            $"配置已自动保存到 {UI_CONFIG_FILE}",
            "确定");
    }

    // 从预制体路径算出“GUI 下的相对文件夹”（与新建分支逻辑一致），扫描命中已有记录时同步用
    private void ComputeFolderPaths(string path, out string folderPath, out string fullFolderPath)
    {
        fullFolderPath = Path.GetDirectoryName(path).Replace("Assets/Project/Prefabs/GUI", "");
        folderPath = fullFolderPath;
        string[] parts = fullFolderPath.Split('/');
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].Equals("GUI", System.StringComparison.OrdinalIgnoreCase))
            {
                folderPath = string.Join("/", parts.Skip(i));
                break;
            }
        }
    }

    void AddItemToLayer(UIItem item)
    {
        // 确保层级字典存在
        if (!layerItems.ContainsKey(item.uiLayer))
        {
            layerItems[item.uiLayer] = new List<UIItem>();
        }

        // 添加项目
        layerItems[item.uiLayer].Add(item);

        // 确保层级展开状态存在
        string layerKey = $"layer_{item.uiLayer}";
        if (!layerFoldoutStates.ContainsKey(layerKey))
            layerFoldoutStates[layerKey] = true;
    }

    // 返回层级下标(int)：命中层名/关键词 → 对应层下标；开发者删了该层则回落默认层，不崩。
    int DetectUILayer(GameObject prefab, string path)
    {
        string name = prefab.name.ToLower();
        string folder = Path.GetDirectoryName(path).ToLower();

        // 将路径分割为各级目录名，用于精确段匹配（避免 "load" 匹配 "download" 这类误判）
        var segments = new HashSet<string>(folder.Replace('\\', '/').Split('/'), StringComparer.OrdinalIgnoreCase);
        bool HasSeg(string s) => segments.Contains(s);

        // 第一优先级：名称或文件夹含完整层名
        if (name.Contains("worldscene")   || HasSeg("worldscene"))   return UILayers.IndexOf("WorldScene");
        if (name.Contains("worldobject")  || HasSeg("worldobject"))  return UILayers.IndexOf("WorldObject");
        if (name.Contains("worldeffect")  || HasSeg("worldeffect"))  return UILayers.IndexOf("WorldEffect");
        if (name.Contains("draglayer")    || HasSeg("draglayer"))    return UILayers.IndexOf("DragLayer");
        if (name.Contains("mainlayer")    || HasSeg("mainlayer"))    return UILayers.IndexOf("MainLayer");
        if (name.Contains("screenlayer")  || HasSeg("screenlayer"))  return UILayers.IndexOf("ScreenLayer");
        if (name.Contains("modallayer")   || HasSeg("modallayer"))   return UILayers.IndexOf("ModalLayer");
        if (name.Contains("poplayer")     || HasSeg("poplayer"))     return UILayers.IndexOf("PopLayer");
        if (name.Contains("guidelayer")   || HasSeg("guidelayer"))   return UILayers.IndexOf("GuideLayer");
        if (name.Contains("toplayer")     || HasSeg("toplayer"))     return UILayers.IndexOf("TopLayer");
        if (name.Contains("loadinglayer") || HasSeg("loadinglayer")) return UILayers.IndexOf("LoadingLayer");
        if (name.Contains("cursorlayer")  || HasSeg("cursorlayer"))  return UILayers.IndexOf("CursorLayer");

        // 第二优先级：按文件夹段名模糊匹配（精确到段，防止误判）
        if (HasSeg("world")    || HasSeg("scene"))     return UILayers.IndexOf("WorldScene");
        if (HasSeg("object")   || HasSeg("character")) return UILayers.IndexOf("WorldObject");
        if (HasSeg("effect")   || HasSeg("damage"))    return UILayers.IndexOf("WorldEffect");
        if (HasSeg("drag")     || HasSeg("follow"))    return UILayers.IndexOf("DragLayer");
        if (HasSeg("pop")      || HasSeg("dialog"))    return UILayers.IndexOf("PopLayer");
        if (HasSeg("modal")    || HasSeg("mask"))      return UILayers.IndexOf("ModalLayer");
        if (HasSeg("guide")    || HasSeg("tutorial"))  return UILayers.IndexOf("GuideLayer");
        if (HasSeg("top")      || HasSeg("notice"))    return UILayers.IndexOf("TopLayer");
        if (HasSeg("loading")  || HasSeg("load"))      return UILayers.IndexOf("LoadingLayer");
        if (HasSeg("cursor")   || HasSeg("mouse"))     return UILayers.IndexOf("CursorLayer");

        return UILayers.DefaultIndex(); // 默认主界面层
    }

    // 静态体检：数图形/材质/纹理/Mask，粗估批次。预制体已加载(扫描时调)，不额外开销。
    // 注意：这是"静态预估"，合批的运行时因素(渲染顺序/图集打包)算不到，精确值请用运行时测。
    void AnalyzeUIStat(UIItem item, GameObject prefab)
    {
        if (prefab == null) return;
        var graphics = prefab.GetComponentsInChildren<Graphic>(true);

        item.graphicCount = graphics.Length;
        item.imageCount = graphics.Count(g => g is Image || g is RawImage);
        item.textCount = graphics.Count(g => g.GetType().Name.Contains("Text")); // UI.Text + TMP 都含"Text"
        item.maskCount = prefab.GetComponentsInChildren<Mask>(true).Length
                       + prefab.GetComponentsInChildren<RectMask2D>(true).Length;
        item.materialCount = graphics.Where(g => g != null).Select(g => g.material).Distinct().Count();
        item.textureCount = graphics.Select(g => g.mainTexture).Where(t => t != null).Distinct().Count();

        // 预估批次(粗算)：不同(材质×纹理)组合 + 每个Mask打断算+1。仅参考。
        int matTex = graphics.Where(g => g.enabled)
                             .Select(g => (g.material, g.mainTexture))
                             .Distinct().Count();
        item.estBatches = Mathf.Max(1, matTex) + item.maskCount;

        // 射线目标数：开了 raycastTarget 的图形(纯装饰却开着=浪费，可关)
        item.raycastCount = graphics.Count(g => g.raycastTarget);

        // 依赖纹理内存(加载后≈占多少RAM)：对预制体所有纹理依赖求运行时内存
        long mem = 0;
        foreach (var dep in AssetDatabase.GetDependencies(item.prefabPath, true))
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture>(dep);
            if (tex != null) mem += UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tex);
        }
        item.memBytes = mem;

        item.analyzed = true;
    }

    // ===== A. 运行时实测批次 =====
    // UnityStats.batches 只在 Play 模式、Game 视图渲染后有效，且是"整帧"总数。
    // 所以做法：记录加载前基准 → 实例化预制体 → 等几帧渲染 → 读差值 ≈ 该界面贡献的批次。
    // 想更纯净：在一个尽量空的场景里进 Play 再测。
    private UIItem _measItem;
    private GameObject _measRoot;
    private int _measBase;
    private int _measFrames;

    void StartMeasureBatches(UIItem item)
    {
        if (!EditorApplication.isPlaying)
        {
            EditorUtility.DisplayDialog("需要运行模式",
                "实测真实批次要在 Play 模式(▶)下进行。\n\n请先点 Unity 顶部的 ▶ 进入运行模式(建议用一个尽量空的场景)，再点【测】。",
                "知道了");
            return;
        }
        // 自愈：若上次测量卡住了，先清干净再开始(不再永久卡死)
        CleanupMeasure();

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(item.prefabPath);
        if (prefab == null) { Debug.LogError($"[UI测批次] 加载失败: {item.prefabPath}"); return; }

        try
        {
            Debug.Log($"[UI测批次] 开始测量: {item.prefabName}");
            _measBase = UnityStats.batches;  // 加载前基准(上一帧)

            var canvasGo = new GameObject("__UIBatchTest__");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvasGo.AddComponent<CanvasScaler>();
            canvasGo.AddComponent<GraphicRaycaster>();
            PrefabUtility.InstantiatePrefab(prefab, canvasGo.transform);
            Canvas.ForceUpdateCanvases();

            _measItem = item;
            _measRoot = canvasGo;
            _measFrames = 4;                 // 等几帧让它真正渲染出来
            EditorApplication.update += MeasureTick;
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[UI测批次] 启动失败: {e}");
            CleanupMeasure();
        }
    }

    void MeasureTick()
    {
        try
        {
            _measFrames--;
            Debug.Log($"[UI测批次] tick 剩 {_measFrames} 帧");
            if (_measFrames > 0) { Repaint(); return; }

            int after = UnityStats.batches;
            if (_measItem != null)
            {
                _measItem.realBatches = Mathf.Max(0, after - _measBase);
                Debug.Log($"[UI测批次] {_measItem.prefabName} 实测 = {_measItem.realBatches} (基准{_measBase} → {after})");
                ShowNotification(new GUIContent($"实测 {_measItem.prefabName} = {_measItem.realBatches} 批"));
                MarkDirty();
            }
            CleanupMeasure();
            Repaint();
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[UI测批次] 测量出错: {e}");
            CleanupMeasure();
        }
    }

    // 清理测量状态(退订/销毁临时对象/复位)，可安全重复调用 → 自愈防卡死
    void CleanupMeasure()
    {
        EditorApplication.update -= MeasureTick;
        if (_measRoot != null) UnityEngine.Object.DestroyImmediate(_measRoot);
        _measItem = null;
        _measRoot = null;
    }

    // 预估批次的颜色(体检红绿灯)
    Color EstBatchColor(int est)
    {
        if (est <= 8)  return new Color(0.40f, 0.80f, 0.45f); // 绿:轻
        if (est <= 16) return new Color(0.95f, 0.70f, 0.20f); // 黄:中
        return new Color(0.90f, 0.35f, 0.30f);                // 红:重
    }

    void FilterUIItems()
    {
        // 清空当前分组
        foreach (var layer in layerItems.Keys.ToList())
        {
            layerItems[layer].Clear();
        }

        // 重新添加所有符合条件的项目
        var filteredItems = allUIItems.Where(item =>
            (string.IsNullOrEmpty(searchText) ||
             item.prefabName.Contains(searchText, System.StringComparison.OrdinalIgnoreCase) ||
             item.folderPath.Contains(searchText, System.StringComparison.OrdinalIgnoreCase) ||
             item.prefabPath.Contains(searchText, System.StringComparison.OrdinalIgnoreCase)) &&
            (!showOnlyActive || item.isActive) &&
           (!_filterByLayer || item.uiLayer == filterLayer)
        );

        foreach (var item in filteredItems)
        {
            AddItemToLayer(item);
        }

        Repaint();
    }

    void SetAllActive(bool active)
    {
        foreach (var item in allUIItems)
        {
            item.isActive = active;
        }
        FilterUIItems();
    }

    void ResetAllLayers()
    {
        // 清空分组
        foreach (var layer in layerItems.Keys.ToList())
        {
            layerItems[layer].Clear();
        }

        foreach (var item in allUIItems)
        {
            item.uiLayer = DetectUILayer(
                AssetDatabase.LoadAssetAtPath<GameObject>(item.prefabPath),
                item.prefabPath
            );
            AddItemToLayer(item);
        }

        // 层级重新识别过了，旧 order 属于旧层区间，全部作废重发
        ReassignAllOrders(allUIItems.OrderBy(i => i.uiLayer).ThenBy(i => i.prefabName).ToList());
        MarkDirty();

        FilterUIItems();
    }

    // 层级中文名 —— 统一走 UILayers(读 UILayerConfig)，支持开发者自定义 displayName
    string GetLayerName(int layer) => UILayers.DisplayName(layer);

    // 层级下拉的显示名数组(按下标顺序)，供 Popup 用
    string[] LayerDisplayNames()
    {
        int n = UILayers.Count;
        var arr = new string[n];
        for (int i = 0; i < n; i++) arr[i] = UILayers.DisplayName(i);
        return arr;
    }

    // 每个层级一个主题色（色条/圆点/统计chip 用）—— 走 UILayers(读 UILayerConfig 的 color)
    Color LayerColor(int layer) => UILayers.LayerColor(layer);

    // ========== 序号占用模型 ==========
    // 一个界面 P 占住闭区间 [P.order, P.order + P.thickness]；thickness = 0 就只占 order 自己。
    // 下面这组方法是「发号 / 手填 / 挤位」三个算法共用的底座，只读 allUIItems，不改任何数据。

    /// <summary>「还没发过号」的标记。只在扫描/迁移的中间态出现，发完号立刻被覆盖，不会落进 json。</summary>
    private const int kUnassignedOrder = int.MinValue;

    /// <summary>本层已发过号的界面，按 order 升序。exclude 用来把「正在被移动的那一行」临时摘出占用。</summary>
    List<UIItem> LayerItemsByOrder(int layer, UIItem exclude = null)
    {
        return allUIItems
            .Where(i => i.uiLayer == layer && i.order != kUnassignedOrder && i != exclude)
            .OrderBy(i => i.order)
            .ToList();
    }

    /// <summary>
    /// 和这一行抢号的另一行；没有就返回 null。重叠 = 两个 [order, order + thickness] 有交集。
    /// 序号全自动维护之后正常操作不会再产生重叠，这里是兜底：万一哪天又出现，列表上能看见，
    /// 而不是只能靠一个个数号发现。
    /// </summary>
    UIItem OverlapPartner(UIItem item)
    {
        if (item.order == kUnassignedOrder) { return null; }

        int from = item.order;
        int to = item.order + Mathf.Max(0, item.thickness);
        foreach (var i in allUIItems)
        {
            if (i == item || i.uiLayer != item.uiLayer || i.order == kUnassignedOrder) { continue; }
            if (from <= i.order + Mathf.Max(0, i.thickness) && i.order <= to) { return i; }
        }
        return null;
    }

    /// <summary>这一行是否越出所在层的 order 区间。越界行在列表里标红，生成常量时跳过。</summary>
    bool IsOrderOutOfRange(UIItem item)
    {
        if (item.order == kUnassignedOrder) { return true; }
        return item.order < UILayers.StartOrder(item.uiLayer)
            || item.order + Mathf.Max(0, item.thickness) > UILayers.EndOrder(item.uiLayer);
    }

    // ========== 序号：全自动推导 ==========
    //
    // 序号不给人填。它是算出来的：同一层按先后顺序，从层区间起点开始一个挨一个排，
    // 每个界面占 thickness + 1 个号。能调的只有两样 —— 先后顺序（拖动 / 上移下移）和厚度。
    // 任何一种改动之后都整层重排，所以列表里永远不会出现空洞、重叠，也不需要谁去手算号。

    /// <summary>
    /// 按给定的先后顺序重排一层：从区间起点开始挨个发号。
    /// 装不下就一个字段都不改，原因写进 <paramref name="error"/> —— 宁可整个操作失败，
    /// 也不能排一半留下半截越界的数据。
    /// </summary>
    bool TryRenumberLayer(int layer, List<UIItem> sequence, out string error)
    {
        error = null;

        int start = UILayers.StartOrder(layer);
        int end = UILayers.EndOrder(layer);
        int need = sequence.Sum(i => Mathf.Max(0, i.thickness) + 1);

        if (need > end - start + 1)
        {
            error = $"「{GetLayerName(layer)}」装不下了：{sequence.Count} 个界面连厚度要占 {need} 个号，" +
                    $"区间 {start} – {end} 只有 {end - start + 1} 个\n" +
                    "请在 UILayerConfig 里调大本层区间，或者把部分界面挪到别的层、调小厚度。";
            return false;
        }

        int n = start;
        foreach (var it in sequence)
        {
            it.order = n;
            n += Mathf.Max(0, it.thickness) + 1;
        }

        MarkDirty();
        return true;
    }

    /// <summary>按当前先后顺序重排一层。顺序取自现在的 order 升序，所以这个操作是幂等的。</summary>
    bool CompactLayer(int layer, out string error)
    {
        List<UIItem> items = LayerItemsByOrder(layer);
        if (items.Count == 0) { error = null; return true; }

        bool ok = TryRenumberLayer(layer, items, out error);
        Repaint();
        return ok;
    }

    /// <summary>重排一层，失败只提示不抛错。给那些「顺手重排一下」的调用点用。</summary>
    void CompactLayer(int layer)
    {
        if (CompactLayer(layer, out string error)) { return; }

        ShowNotification(new GUIContent("⚠ " + error.Split('\n')[0]));
        Debug.LogWarning($"[NRFramework] 重排层级失败：{error}");
    }

    /// <summary>本层末尾之后的第一个空号；空层就是区间起点。新界面接在这里。</summary>
    int AppendToLayerEnd(UIItem item)
    {
        int layer = item.uiLayer;
        int start = UILayers.StartOrder(layer);
        int end = UILayers.EndOrder(layer);

        int n = start;
        foreach (var other in LayerItemsByOrder(layer, item))
        {
            n = Mathf.Max(n, other.order + Mathf.Max(0, other.thickness) + 1);
        }

        if (n + Mathf.Max(0, item.thickness) > end)
        {
            Debug.LogError($"[NRFramework] 层「{GetLayerName(layer)}」的区间 [{start}, {end}] 已经放不下 " +
                           $"{item.prefabName}（需要 {Mathf.Max(0, item.thickness) + 1} 个连续号）。" +
                           "该项会标红且不生成常量，请在 UILayerConfig 里调大本层区间，或调小面板的厚度。");
        }
        return n;
    }

    /// <summary>把 src 插到 dst 前面（同层），然后整层重排。拖动落点走这里。</summary>
    void MoveItemBefore(UIItem src, UIItem dst)
    {
        if (src == dst || src.uiLayer != dst.uiLayer) { return; }

        List<UIItem> seq = LayerItemsByOrder(src.uiLayer);
        seq.Remove(src);

        int at = seq.IndexOf(dst);
        if (at < 0) { return; }

        seq.Insert(at, src);
        ApplySequence(src.uiLayer, seq);
    }

    /// <summary>在本层内把一行上移/下移一格。step = -1 上移，+1 下移。</summary>
    void MoveItemByStep(UIItem item, int step)
    {
        List<UIItem> seq = LayerItemsByOrder(item.uiLayer);
        int at = seq.IndexOf(item);
        int to = at + step;
        if (at < 0 || to < 0 || to >= seq.Count) { return; }

        seq[at] = seq[to];
        seq[to] = item;
        ApplySequence(item.uiLayer, seq);
    }

    /// <summary>按新顺序重排一层；排不下就提示并整体放弃（此时 order 一个都没动）。</summary>
    void ApplySequence(int layer, List<UIItem> seq)
    {
        if (!TryRenumberLayer(layer, seq, out string error))
        {
            ShowNotification(new GUIContent("⚠ " + error.Split('\n')[0]));
            Debug.LogWarning($"[NRFramework] 调序没生效：{error}");
            return;
        }
        Repaint();
    }

    // ========== 厚度：写回预制体 ==========

    /// <summary>
    /// 列表里改厚度的入口。厚度的权威来源是预制体，所以要写回去；厚度一变，本层的号全要重算。
    /// 顺序很讲究：先确认本层还装得下 → 再写预制体 → 最后重排。
    /// 任何一步失败都整体放弃，不留「预制体改了但序号没动」这种对不上的状态。
    /// </summary>
    void SetThicknessByHand(UIItem item, int typed)
    {
        int newThickness = Mathf.Max(0, typed);   //负厚度会让「占 thickness + 1 个号」变成占 0 个，直接夹掉
        if (newThickness == item.thickness) { return; }

        int oldThickness = item.thickness;
        item.thickness = newThickness;

        //容量预检。放在写预制体之前 —— 先写了再发现排不下，预制体和配置就对不上了
        int layer = item.uiLayer;
        int need = LayerItemsByOrder(layer).Sum(i => Mathf.Max(0, i.thickness) + 1);
        int capacity = UILayers.EndOrder(layer) - UILayers.StartOrder(layer) + 1;
        if (need > capacity)
        {
            item.thickness = oldThickness;
            string error = $"加到 {newThickness} 之后「{GetLayerName(layer)}」要占 {need} 个号，超过区间容量 {capacity}";
            ShowNotification(new GUIContent("⚠ " + error));
            Debug.LogWarning($"[NRFramework] 厚度没改成：{error}。请调大本层区间，或把部分界面挪到别的层。");
            return;
        }

        if (!WriteThicknessToPrefab(item.prefabPath, newThickness))
        {
            item.thickness = oldThickness;
            ShowNotification(new GUIContent("⚠ 写入预制体失败，详见 Console"));
            return;
        }

        CompactLayer(layer);
        Repaint();
    }

    /// <summary>把厚度写进预制体根节点的 UIPanelBehaviour。走 LoadPrefabContents，不碰场景里的实例。</summary>
    bool WriteThicknessToPrefab(string prefabPath, int thickness)
    {
        if (string.IsNullOrEmpty(prefabPath)) { return false; }

        GameObject root = null;
        try
        {
            root = PrefabUtility.LoadPrefabContents(prefabPath);

            UIPanelBehaviour pb = root.GetComponent<UIPanelBehaviour>();
            if (pb == null)
            {
                Debug.LogError($"[NRFramework] 预制体 \"{prefabPath}\" 根节点上没有 UIPanelBehaviour，厚度没写进去。");
                return false;
            }

            //m_Thickness 是 private [SerializeField]，只能走 SerializedObject 改
            var so = new SerializedObject(pb);
            so.FindProperty("m_Thickness").intValue = thickness;
            so.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[NRFramework] 写入预制体 \"{prefabPath}\" 的厚度失败：{e.Message}");
            return false;
        }
        finally
        {
            //LoadPrefabContents 开的是一个隐藏场景，不卸会一直挂着
            if (root != null) { PrefabUtility.UnloadPrefabContents(root); }
        }
    }

    // ========== 读入：厚度回读 / 旧配置迁移 / 跳转ID 发号 ==========

    /// <summary>
    /// 从预制体回读 thickness，以预制体为准（json 里存的那份只是镜像）。
    /// 这里用根节点 GetComponent 而不是 GetComponentInChildren，是为了和运行时 UIView.CreateAsync 取组件的方式保持一致 ——
    /// 否则挂在子节点上的 Behaviour 在编辑器里能读出厚度，运行时却根本创建不出面板。
    /// </summary>
    /// <returns>有没有任何一行的厚度被改过。</returns>
    bool SyncThicknessFromPrefabs()
    {
        bool changed = false;
        foreach (var item in allUIItems)
        {
            if (string.IsNullOrEmpty(item.prefabPath)) { continue; }

            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(item.prefabPath);
            if (prefab == null) { continue; }

            UIPanelBehaviour pb = prefab.GetComponent<UIPanelBehaviour>();
            if (pb == null) { continue; }

            int t = Mathf.Max(0, pb.thickness);
            if (t != item.thickness) { item.thickness = t; changed = true; }
        }
        return changed;
    }

    /// <summary>
    /// 旧配置迁移：给每一层按当前的先后顺序重新发号。
    /// configVersion 0（只有废弃的 sortOrder）和 1（层级区间加宽前发的号）都走这里。
    /// </summary>
    void MigrateToOrderModel()
    {
        // 排序键按「层 → 旧序号 → 旧排序值 → 名字」。
        // v1 配置里 order 是有意义的，用它才能保住开发者手工排好的先后；
        // v0 配置里 order 全是 0，自然落到 sortOrder 上。
        ReassignAllOrders(allUIItems
            .OrderBy(i => i.uiLayer)
            .ThenBy(i => i.order)
            .ThenBy(i => i.sortOrder)
            .ThenBy(i => i.prefabName)
            .ToList());

        foreach (var it in allUIItems) { it.sortOrder = 0; }   //旧字段作废，别留着误导人

        MarkDirty();
        Debug.Log($"[NRFramework] 配置已按当前层级区间重新发号（{allUIItems.Count} 个界面，层内先后顺序保持不变）。记得点【保存配置】写回 json。");
    }

    /// <summary>
    /// 作废所有界面的 order，按给定顺序逐个重发。整层换位（迁移、重置层级）才用，日常改一行不要走这里。
    /// <paramref name="ordered"/> 必须覆盖 allUIItems 的全部元素，漏掉的会停在「未发号」状态。
    /// </summary>
    void ReassignAllOrders(List<UIItem> ordered)
    {
        foreach (var it in allUIItems) { it.order = kUnassignedOrder; }

        //每层一个游标，按给定顺序挨个往后排
        var cursor = new Dictionary<int, int>();
        foreach (var it in ordered)
        {
            int layer = it.uiLayer;
            if (!cursor.TryGetValue(layer, out int n)) { n = UILayers.StartOrder(layer); }

            it.order = n;
            cursor[layer] = n + Mathf.Max(0, it.thickness) + 1;

            if (n + Mathf.Max(0, it.thickness) > UILayers.EndOrder(layer))
            {
                Debug.LogError($"[NRFramework] 层「{GetLayerName(layer)}」的区间 " +
                               $"[{UILayers.StartOrder(layer)}, {UILayers.EndOrder(layer)}] 放不下 {it.prefabName}，" +
                               "该项会标红且不生成常量。请在 UILayerConfig 里调大本层区间，或调小面板的厚度。");
            }
        }
    }

    /// <summary>给没有 jumpId 的界面发号。已经有号的照读不动，删界面也不回收号。</summary>
    void AssignMissingJumpIds()
    {
        bool changed = false;
        foreach (var item in allUIItems)
        {
            if (item.jumpId >= kFirstJumpId) { continue; }
            item.jumpId = nextJumpId;
            nextJumpId++;
            changed = true;
        }
        if (changed) { MarkDirty(); }
    }

    /// <summary>
    /// 读配置 / 扫描之后统一补齐：厚度回读 → 旧配置迁移 → 给没号的发号 → 跳转ID 发号。
    /// </summary>
    void NormalizeAfterLoad(int loadedConfigVersion)
    {
        //必须先回读厚度：发号要按 [order, order + thickness] 占位，厚度不对就会发出重叠的号
        SyncThicknessFromPrefabs();

        if (loadedConfigVersion < kAutoOrderVersion)
        {
            MigrateToOrderModel();
        }
        else
        {
            AssignPendingOrders();
        }

        AssignMissingJumpIds();
    }

    void AssignPendingOrders()
    {
        foreach (var item in allUIItems)
        {
            if (item.order != kUnassignedOrder) continue;
            item.order = AppendToLayerEnd(item);
            MarkDirty();
        }
    }

    // ========== 配置保存和加载 ==========

    void SaveConfig()
    {
        //【已废弃】发号游标。序号改成按「先后顺序 + 厚度」现算之后就不需要记游标了，
        //这里写个空表只是为了让旧版本读到这个文件时不至于炸。
        var autoStates = new List<UILayerAutoState>();

        UIConfigData config = new UIConfigData
        {
            configVersion = kConfigVersion,
            uiItems = allUIItems,
            scanPaths = customScanPaths,
            layerAutoStates = autoStates,
            nextJumpId = nextJumpId,
            //导出路径/格式是每台机器自己的事，存 EditorPrefs，这里一律写空，
            //免得谁的桌面路径被提交上去，别人拉下来又改回自己的，白白冲突
            csvExportPath = "",
            exportFormat = 0,
            csvReservedRows = csvReservedRows,
            csvReservedCols = csvReservedCols,
            exportTime = System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            totalCount = allUIItems.Count
        };

        string json = JsonUtility.ToJson(config, true);

        // 保存到Resources目录
        string resourcesPath = Application.dataPath + "/Resources";
        if (!Directory.Exists(resourcesPath))
            Directory.CreateDirectory(resourcesPath);

        //显式 UTF-8 不带 BOM：备注是中文，靠默认编码不踏实；
        //不写 BOM 是因为 JSON 规范不允许，带了会让别的语言的 json 解析器报错
        File.WriteAllText(UI_CONFIG_FILE, json, new UTF8Encoding(false));
        _canDiscover = true;
        AssetDatabase.Refresh();

        ClearDirty();   // 已保存，清掉标题的 *
        Debug.Log($"配置已保存: {UI_CONFIG_FILE}");
    }

    // 加载失败时禁止自动发现，避免把损坏的配置当成空项目。
    bool LoadConfig(bool notify = false)
    {
        if (!File.Exists(UI_CONFIG_FILE))
        {
            Debug.LogWarning("配置文件不存在，请先扫描并保存配置");
            if (notify) ShowNotification(new GUIContent("⚠ 无配置文件，请先扫描并保存"));
            return false;
        }

        try
        {
            string json = File.ReadAllText(UI_CONFIG_FILE);
            UIConfigData config = JsonUtility.FromJson<UIConfigData>(json);
            if (config == null || config.uiItems == null || config.uiItems.Any(it => it == null))
                throw new InvalidDataException("UI 配置缺少有效的界面列表");

            // 更新数据
            allUIItems = config.uiItems;
            if (config.scanPaths != null && config.scanPaths.Count > 0)
                customScanPaths = config.scanPaths;

            // config.layerAutoStates 是废弃字段，读进来直接丢掉：序号现在是算出来的，不再有游标
            // 旧文件没有 nextJumpId，JsonUtility 不会赋值，字段初始化器留下的就是 kFirstJumpId。
            // 但人为把它改小于起始号也不该接受，统一夹一下。
            nextJumpId = Mathf.Max(kFirstJumpId, config.nextJumpId);
            foreach (var item in allUIItems)
                if (item.jumpId >= nextJumpId) nextJumpId = item.jumpId + 1;

            //config 里的 csvExportPath / exportFormat 是废弃字段，不读：它们改存 EditorPrefs 了
            csvReservedRows = Mathf.Max(0, config.csvReservedRows);
            csvReservedCols = Mathf.Max(0, config.csvReservedCols);

            if (config.configVersion < kPendingLayerVersion)
                foreach (var it in allUIItems) it.layerConfirmed = true;

            // 重新分组
            layerItems.Clear();
            layerFoldoutStates.Clear();

            // 初始化所有层级
            InitializeAllLayers();

            foreach (var item in allUIItems)
            {
                AddItemToLayer(item);
            }

            // 厚度以预制体为准；仅旧排序模型需要重新发号。
            NormalizeAfterLoad(config.configVersion);

            FilterUIItems();
            Debug.Log($"配置加载完成: {allUIItems.Count} 个UI项");
            if (notify) ShowNotification(new GUIContent($"✅ 已加载 {allUIItems.Count} 个 UI"));
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogError($"加载配置失败: {e.Message}");
            if (notify) ShowNotification(new GUIContent("❌ 加载失败，详见 Console"));
            return false;
        }
    }
    void GenerateUIPathConstants()
    {
        if (allUIItems.Count == 0)
        {
            EditorUtility.DisplayDialog("错误", "没有可生成的UI数据，请先扫描UI", "确定");
            return;
        }

        // 重名校验：变量名(=预制体名)重复会让生成的常量类出现同名 const → 编译报错。先拦下。
        var dupGroups = allUIItems
            .Where(i => i.isActive)
            .GroupBy(i => GetVariableName(i.prefabName))
            .Where(g => g.Count() > 1)
            .ToList();
        if (dupGroups.Count > 0)
        {
            var sbDup = new StringBuilder("以下预制体重名，会导致生成的常量类编译报错，请先改名后再生成：\n");
            foreach (var g in dupGroups)
            {
                sbDup.AppendLine($"\n【{g.Key}】×{g.Count()}");
                foreach (var it in g) sbDup.AppendLine($"    {it.prefabPath}");
            }
            Debug.LogError($"[UI管理器] 生成中止：存在重名\n{sbDup}");
            EditorUtility.DisplayDialog("发现重名，已中止生成", sbDup.ToString(), "确定");
            return;
        }

        // 跳转ID 重复校验。UIInfoByJumpId 是字典初始化器，重复键会在静态构造里抛 ArgumentException，
        // 那时候整个 UIPathConstants 都用不了，报错还指不到源头 —— 必须在生成前拦下。
        // 正常发号不会重复，手工编辑过 UIConfig.json 才可能出现。
        var dupIds = allUIItems
            .Where(i => i.isActive)
            .GroupBy(i => i.jumpId)
            .Where(g => g.Count() > 1)
            .ToList();
        if (dupIds.Count > 0)
        {
            var sbId = new StringBuilder("以下界面的跳转ID 重复，会让生成的字典在运行时抛异常，请先改掉再生成：\n");
            foreach (var g in dupIds)
            {
                sbId.AppendLine($"\n【ID {g.Key}】×{g.Count()}");
                foreach (var it in g) { sbId.AppendLine($"    {it.prefabPath}"); }
            }
            sbId.AppendLine("\n跳转ID 由管理器自动发放、正常不会重复；出现重复一般是手工改过 UIConfig.json。");
            Debug.LogError($"[UI管理器] 生成中止：跳转ID 重复\n{sbId}");
            EditorUtility.DisplayDialog("跳转ID 重复，已中止生成", sbId.ToString(), "确定");
            return;
        }

        StringBuilder sb = new StringBuilder();

        // 文件头部
        sb.AppendLine("// ===========================================");
        sb.AppendLine("// 自动生成的UI路径常量类");
        sb.AppendLine("// 生成时间: " + System.DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        sb.AppendLine("// 总数量: " + allUIItems.Count);
        sb.AppendLine("// ===========================================");
        sb.AppendLine();
        sb.AppendLine("using System.Collections.Generic;");
        sb.AppendLine();
        sb.AppendLine("public static class UIPathConstants");
        sb.AppendLine("{");
        sb.AppendLine();

        // 添加UILayer枚举定义在最前面
        sb.AppendLine("    // ===== UI层级定义 ===== //");
        sb.AppendLine("    public enum UILayer");
        sb.AppendLine("    {");
        foreach (var layer in allLayers)
        {
            string layerName = GetLayerName(layer);
            sb.AppendLine($"        /// <summary>");
            sb.AppendLine($"        /// {layerName}");
            sb.AppendLine($"        /// </summary>");
            sb.AppendLine($"        {UILayers.EngName(layer)} = {layer},");
        }
        sb.AppendLine("    }");
        sb.AppendLine();

        // 按层级分组
        // 跳过层级已失效(下标越界=原层被删)的项：否则会生成 UILayer.XXX(不存在成员)导致使用方编译错。
        // 这类项应先在"待确认区"重选层级后再生成。
        int _skipped = allUIItems.Count(item => item.isActive && (item.uiLayer < 0 || item.uiLayer >= UILayers.Count));
        var groupedByLayer = allUIItems
            .Where(item => item.isActive && item.uiLayer >= 0 && item.uiLayer < UILayers.Count)
            .GroupBy(item => item.uiLayer)
            .OrderBy(group => group.Key);

        int constantIndex = 0;

        // 序号越界被跳过的项，攒起来最后一次性报出来（逐个 LogError 会把 Console 刷爆）
        var _outOfRange = new List<string>();

        // 准备字典数据
        var uiPathDictEntries = new List<string>();
        var uiLayerDictEntries = new List<string>();
        var uiInfoByNameEntries = new List<string>();
        var uiInfoByIdEntries = new List<string>();

        foreach (var layerGroup in groupedByLayer)
        {
            // 层级注释
            string layerName = GetLayerName(layerGroup.Key);
            sb.AppendLine($"    // ===== {layerName} ({layerGroup.Key}) ===== //");
            sb.AppendLine();

            // 该层级下的所有UI，按 Canvas 序号升序
            foreach (var item in layerGroup.OrderBy(i => i.order == kUnassignedOrder ? int.MaxValue : i.order).ThenBy(i => i.prefabName))
            {
                // 序号越界的项不生成：它的 sortingOrder 落在本层区间之外，真拿去开界面会串到别的层上。
                // 宁可编译期就报"找不到这个常量"，也不要等到线上才发现界面盖错了层。
                if (IsOrderOutOfRange(item))
                {
                    _outOfRange.Add($"{item.prefabPath}（序号 {(item.order == kUnassignedOrder ? "未发号" : item.order.ToString())}，" +
                                    $"厚度 {item.thickness}，{layerName}区间 [{UILayers.StartOrder(item.uiLayer)}, {UILayers.EndOrder(item.uiLayer)}]）");
                    continue;
                }

                // 生成变量名（保持与预制体名称相同，移除文件扩展名）
                string variableName = GetVariableName(item.prefabName);
                string enumName = UILayers.EngName(item.uiLayer);

                sb.AppendLine($"    /// <summary>");
                sb.AppendLine($"    /// {item.prefabName}");
                //备注不进生成的常量文件：它是给人看的说明，随时会改，
                //写进来等于每次改句话都要重新生成一遍、还让整个文件产生 diff
                sb.AppendLine($"    /// 路径: {item.prefabPath}");
                sb.AppendLine($"    /// 层级: {layerName}");
                sb.AppendLine($"    /// 层级值: {item.uiLayer}");
                sb.AppendLine($"    /// 序号: {item.order}  厚度: {item.thickness}  (占用 {item.order}~{item.order + item.thickness})");
                sb.AppendLine($"    /// 跳转ID: {item.jumpId}");
                sb.AppendLine($"    /// </summary>");

                // 路径常量 - 使用 预制体名_UIPanel 格式
                sb.AppendLine($"    public const string {variableName}_UIPanel = \"{item.prefabPath}\";");

                // 层级常量 - 使用 预制体名_UIlayer 格式
                sb.AppendLine($"    public const int {variableName}_UIlayer = {item.uiLayer};");

                // 根 Canvas 的 sortingOrder —— 开界面时传给 CreatePanelAsync 的第 3 个参数
                sb.AppendLine($"    public const int {variableName}_Order = {item.order};");

                // 本面板额外预留的层数
                sb.AppendLine($"    public const int {variableName}_Thickness = {item.thickness};");

                // 跳转ID，和序号无关，策划表里用这个当主键
                sb.AppendLine($"    public const int {variableName}_JumpId = {item.jumpId};");

                sb.AppendLine();

                // 添加字典条目
                uiPathDictEntries.Add($"            {{ \"{variableName}\", {variableName}_UIPanel }}");
                uiLayerDictEntries.Add($"            {{ \"{variableName}\", UILayer.{enumName} }}");

                string info = $"new UIInfo(\"{variableName}\", {variableName}_UIPanel, {variableName}_UIlayer, " +
                              $"{variableName}_Order, {variableName}_Thickness, {variableName}_JumpId)";
                uiInfoByNameEntries.Add($"            {{ \"{variableName}\", {info} }}");
                uiInfoByIdEntries.Add($"            {{ {variableName}_JumpId, {info} }}");

                constantIndex++;
            }

            sb.AppendLine();
        }

        // 生成字典部分
        sb.AppendLine("    // ===== UI路径字典 ===== //");
        sb.AppendLine("    public static readonly Dictionary<string, string> UIPathDictionary = new Dictionary<string, string>()");
        sb.AppendLine("    {");
        sb.AppendLine(string.Join(",\n", uiPathDictEntries));
        sb.AppendLine("    };");
        sb.AppendLine();

        sb.AppendLine("    // ===== UI层级字典 ===== //");
        sb.AppendLine("    public static readonly Dictionary<string, UILayer> UILayerDictionary = new Dictionary<string, UILayer>()");
        sb.AppendLine("    {");
        sb.AppendLine(string.Join(",\n", uiLayerDictEntries));
        sb.AppendLine("    };");
        sb.AppendLine();

        // 一个界面的全部信息打包在一起。上面两份字典只能各查一项，开个面板要查两次、
        // 而且拿不到序号 —— 这份是它们的超集，新代码直接用这个。
        sb.AppendLine("    // ===== UI 信息（路径 + 层级 + 序号 + 厚度 + 跳转ID） ===== //");
        sb.AppendLine("    public readonly struct UIInfo");
        sb.AppendLine("    {");
        sb.AppendLine("        /// <summary>预制体名，也是 xxx_Temp 逻辑类去掉后缀的部分</summary>");
        sb.AppendLine("        public readonly string name;");
        sb.AppendLine("        public readonly string path;");
        sb.AppendLine("        /// <summary>层级下标，拿去索引 Game.Instance.uiRoots</summary>");
        sb.AppendLine("        public readonly int layer;");
        sb.AppendLine("        /// <summary>根 Canvas 的 sortingOrder</summary>");
        sb.AppendLine("        public readonly int order;");
        sb.AppendLine("        public readonly int thickness;");
        sb.AppendLine("        public readonly int jumpId;");
        sb.AppendLine();
        sb.AppendLine("        public UIInfo(string name, string path, int layer, int order, int thickness, int jumpId)");
        sb.AppendLine("        {");
        sb.AppendLine("            this.name = name; this.path = path; this.layer = layer;");
        sb.AppendLine("            this.order = order; this.thickness = thickness; this.jumpId = jumpId;");
        sb.AppendLine("        }");
        sb.AppendLine("    }");
        sb.AppendLine();

        sb.AppendLine("    /// <summary>按预制体名查。代码里知道要开哪个界面时用这个。</summary>");
        sb.AppendLine("    public static readonly Dictionary<string, UIInfo> UIInfoDictionary = new Dictionary<string, UIInfo>()");
        sb.AppendLine("    {");
        sb.AppendLine(string.Join(",\n", uiInfoByNameEntries));
        sb.AppendLine("    };");
        sb.AppendLine();

        sb.AppendLine("    /// <summary>按跳转ID 查。策划表里配的跳转、红点、引导指向走这个。</summary>");
        sb.AppendLine("    public static readonly Dictionary<int, UIInfo> UIInfoByJumpId = new Dictionary<int, UIInfo>()");
        sb.AppendLine("    {");
        sb.AppendLine(string.Join(",\n", uiInfoByIdEntries));
        sb.AppendLine("    };");
        sb.AppendLine();

        sb.AppendLine("}");

        // 写入文件
        string directory = Path.GetDirectoryName(UI_PATH_CONSTANTS_FILE);
        if (!Directory.Exists(directory))
            Directory.CreateDirectory(directory);

        File.WriteAllText(UI_PATH_CONSTANTS_FILE, sb.ToString());
        AssetDatabase.Refresh();

        Debug.Log($"UI路径常量生成完成！");
        Debug.Log($"文件路径: {UI_PATH_CONSTANTS_FILE}");
        Debug.Log($"生成常量数量: {constantIndex}");
        if (_skipped > 0) Debug.LogWarning($"[UI管理器] 有 {_skipped} 个 UI 因层级已失效被跳过(未生成常量)，请到待确认区重选层级后再生成。");
        if (_outOfRange.Count > 0)
        {
            Debug.LogError($"[UI管理器] 有 {_outOfRange.Count} 个 UI 的序号超出所在层级的区间，已跳过(未生成常量)：\n  " +
                           string.Join("\n  ", _outOfRange) +
                           "\n请在 UI 管理器里把这些界面的序号改回区间内，或在 UILayerConfig 里调大对应层级的区间。");
        }
        Debug.Log($" 生成字典: UIPathDictionary / UILayerDictionary / UIInfoDictionary / UIInfoByJumpId (各 {uiPathDictEntries.Count} 条)");

        EditorUtility.DisplayDialog(_outOfRange.Count > 0 ? "生成完成（有跳过项）" : "生成成功",
            $"UI路径常量生成完成！\n\n" +
            $"文件: {UI_PATH_CONSTANTS_FILE}\n" +
            $"生成常量数量: {constantIndex}\n" +
            (_outOfRange.Count > 0 ? $"⚠ 序号越界被跳过: {_outOfRange.Count} 个（详见 Console）\n" : "") +
            $"生成字典: UIPathDictionary ({uiPathDictEntries.Count}项)\n" +
            $"        UILayerDictionary ({uiLayerDictEntries.Count}项)\n" +
            $"生成时间: {System.DateTime.Now:HH:mm:ss}",
            "确定");
    }

    // ========== 备注 ==========
    //
    // 直接把备注画在行里，而不是只给个按钮：别人扫一眼列表就知道每个界面是干什么的，
    // 得点开才看得到的信息，基本等于没有。点一下进小窗编辑，点窗口外面就关。

    private const float kNoteWidth = 190f;

    private GUIStyle _noteStyle, _noteEmptyStyle;

    private GUIStyle NoteStyle => _noteStyle ??= new GUIStyle(EditorStyles.label)
    {
        fontSize = 13,
        alignment = TextAnchor.MiddleLeft,
        padding = new RectOffset(6, 6, 0, 0),
    };

    private GUIStyle NoteEmptyStyle => _noteEmptyStyle ??= new GUIStyle(NoteStyle)
    {
        fontStyle = FontStyle.Italic,
    };

    void DrawNoteField(UIItem item, float lineH)
    {
        bool has = !string.IsNullOrEmpty(item.desc);
        //空状态写「点击备注」而不是「备注」：后者看着像个列标题，没人知道它能点
        string shown = has ? item.desc.Replace("\n", " ") : "＋ 点击备注";

        Color c0 = GUI.contentColor;
        GUI.contentColor = has ? new Color(0.72f, 0.86f, 0.62f) : new Color(1f, 1f, 1f, 0.28f);

        //按钮用 label 样式：要的是「一段可以点的文字」，不是一颗按钮
        if (GUILayout.Button(new GUIContent(shown,
                has ? item.desc + "\n\n（点击编辑）" : "给这个界面写句人话：它是什么功能。\n" +
                      "自己过两个月回来看、策划对着导出表找界面，都靠这一列"),
                has ? NoteStyle : NoteEmptyStyle, GUILayout.Width(kNoteWidth), GUILayout.Height(lineH)))
        {
            NoteWindow.Open(this, item);
        }

        GUI.contentColor = c0;

        //有备注时左边加一道竖线，和旁边的数字列分开
        if (has && Event.current.type == EventType.Repaint)
        {
            Rect r = GUILayoutUtility.GetLastRect();
            EditorGUI.DrawRect(new Rect(r.x, r.y + 3, 2, r.height - 6), new Color(0.45f, 0.7f, 0.4f, 0.8f));
        }
    }

    /// <summary>
    /// 备注编辑小窗。固定开在管理器窗口正中间，不跟着点击位置跑 ——
    /// 贴着行弹的话，靠近窗口底部的行会把小窗挤出屏幕，还得反过来算要不要往上翻。
    /// 用 ShowAsDropDown 是为了「点外面自动关」，失焦即关，关的时候写回。
    /// </summary>
    private class NoteWindow : EditorWindow
    {
        private const float kWidth = 520f;
        private const float kHeight = 280f;

        private UIEditorManagerWindow _owner;
        private UIItem _item;
        private string _text = "";
        private Vector2 _scroll;
        private bool _focused;

        private static GUIStyle _area, _title, _hint, _btn;

        private static GUIStyle Area => _area ??= new GUIStyle(EditorStyles.textArea)
        {
            wordWrap = true,       // 长句子折行，不然一行横着拉出去看不见
            fontSize = 16,
            padding = new RectOffset(8, 8, 8, 8),
        };

        private static GUIStyle Title => _title ??= new GUIStyle(EditorStyles.boldLabel) { fontSize = 16 };

        private static GUIStyle Hint => _hint ??= new GUIStyle(EditorStyles.label)
        {
            fontSize = 12,
            wordWrap = true,
            normal = { textColor = new Color(1f, 1f, 1f, 0.55f) },
        };

        private static GUIStyle Btn => _btn ??= new GUIStyle(GUI.skin.button) { fontSize = 14 };

        public static void Open(UIEditorManagerWindow owner, UIItem item)
        {
            var w = CreateInstance<NoteWindow>();
            w._owner = owner;
            w._item = item;
            w._text = item.desc ?? "";

            //ShowAsDropDown 是「挂在这个矩形下面」，所以给一个高度为 0、落在管理器窗口正中偏上的锚点，
            //小窗往下展开之后正好居中。owner.position 本来就是屏幕坐标，不用再转换。
            Rect owns = owner.position;
            var anchor = new Rect(owns.center.x - kWidth * 0.5f, owns.center.y - kHeight * 0.5f, kWidth, 0);
            w.ShowAsDropDown(anchor, new Vector2(kWidth, kHeight));
        }

        void OnGUI()
        {
            if (_item == null) { Close(); return; }

            GUILayout.Space(8);
            GUILayout.Label($"备注 · {_item.prefabName}", Title);
            GUILayout.Label("写清楚这是什么界面，比如「天梯排行榜」。自己和策划都靠它找界面。", Hint);
            GUILayout.Space(6);

            //文本区放进滚动视图：备注写长了能往下滚，不会把保存按钮顶出窗口
            _scroll = EditorGUILayout.BeginScrollView(_scroll, GUILayout.ExpandHeight(true));
            GUI.SetNextControlName("NoteField");
            //高度给 MinHeight 而不是固定值：内容变多时输入框自己长高，配合外面的滚动条
            _text = EditorGUILayout.TextArea(_text, Area, GUILayout.ExpandHeight(true), GUILayout.MinHeight(130));
            EditorGUILayout.EndScrollView();

            //打开就把光标放进输入框，省得还得点一下
            if (!_focused && Event.current.type == EventType.Repaint)
            {
                _focused = true;
                EditorGUI.FocusTextInControl("NoteField");
            }

            GUILayout.Space(4);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label("点窗口外面即可关闭，内容自动保存", Hint, GUILayout.Height(26));
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("保存", Btn, GUILayout.Width(84), GUILayout.Height(26)))
            {
                Close();
            }
            EditorGUILayout.EndHorizontal();
            GUILayout.Space(8);
        }

        //统一在关闭时落库：点「保存」和点窗口外面走的是同一条路，不会出现「点外面就白写了」
        void OnDestroy()
        {
            if (_item == null || _owner == null) { return; }
            string trimmed = (_text ?? "").Trim();
            if (trimmed == (_item.desc ?? "")) { return; }
            _item.desc = trimmed;
            _owner.MarkDirty();
            _owner.Repaint();
        }
    }

    // ========== 跳转ID 表 ==========
    //
    // 这一页不存任何东西，每帧直接读 allUIItems 画出来，所以切过来永远是最新的，
    // 直接读取自动发现或完整扫描后的 UI 列表。

    void DrawExportPage()
    {
        GUILayout.Space(8);
        GUILayout.Label("跳转ID 表", ExportTitleStyle);
        GUILayout.Space(4);

        GUILayout.Label(
            "定位一个界面有两种方式：\n" +
            "    按脚本类名（Ui_Xxx_Temp）—— 代码里写死开哪个界面时用，有编译期检查\n" +
            "    按跳转ID（10000）—— 界面由数据决定时用，比如红点指向、公告跳转、新手引导\n" +
            "\n" +
            "给策划配表一律用 ID：预制体改名时类名会跟着变，ID 不会。\n" +
            "ID 由 UI 页自动发放、不重复，这里只读。策划填在自己的表里就行，什么格式都可以 —— 代码只认这个 int。",
            ExportTipStyle);
        GUILayout.Space(6);

        var rows = allUIItems
            .Where(i => i.isActive)
            .OrderBy(i => i.jumpId)
            .ToList();

        //重复ID 会让生成的 UIInfoByJumpId 在静态构造时抛异常，这页是最该看见它的地方
        var dupIds = new HashSet<int>(rows.GroupBy(i => i.jumpId).Where(g => g.Count() > 1).Select(g => g.Key));

        DrawExportToolbar(rows, dupIds);

        var shown = string.IsNullOrWhiteSpace(_exportSearch)
            ? rows
            : rows.Where(i => i.jumpId.ToString().Contains(_exportSearch.Trim())
                           || i.prefabName.IndexOf(_exportSearch.Trim(), StringComparison.OrdinalIgnoreCase) >= 0
                           //备注也能搜：知道"背包"两个字但想不起预制体叫什么，这是最常见的找法
                           || (!string.IsNullOrEmpty(i.desc)
                               && i.desc.IndexOf(_exportSearch.Trim(), StringComparison.OrdinalIgnoreCase) >= 0))
                  .ToList();

        DrawExportHeader();

        _exportScroll = EditorGUILayout.BeginScrollView(_exportScroll);
        if (shown.Count == 0)
        {
            GUILayout.Space(8);
            GUILayout.Label(rows.Count == 0
                ? "还没有激活的界面。请到 UI 页检查扫描路径和激活状态。"
                : "没有匹配的界面。", ExportSubStyle);
        }
        for (int i = 0; i < shown.Count; i++)
        {
            DrawExportRow(shown[i], i, dupIds.Contains(shown[i].jumpId));
        }

        //不满 30 行也把 30 行的高度占住：空行画出隔行底色，一眼看出这是个能往下滚的表，
        //而不是「就这么几条、下面是死空白」。超过 30 行自然往下接，不用管。
        DrawExportFillerRows(shown.Count);

        EditorGUILayout.EndScrollView();
    }

    /// <summary>补齐到 kExportMinRows 行的空行。只画底色，不占交互。</summary>
    void DrawExportFillerRows(int drawn)
    {
        for (int i = drawn; i < kExportMinRows; i++)
        {
            Rect r = EditorGUILayout.BeginHorizontal(GUILayout.Height(kExportRowHeight));
            GUILayout.Space(1);
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            if (Event.current.type == EventType.Repaint && i % 2 == 1)
            {
                EditorGUI.DrawRect(r, new Color(1f, 1f, 1f, 0.02f));
            }
        }
    }

    // 列宽。字放大了，列也得跟着放宽，否则长一点的界面名会被截断成 "Ui_XXX_Te..."
    private const float kExportRowHeight = 30f;
    private const float kExportIdWidth = 120f;
    private const float kExportNameWidth = 320f;
    private const float kExportDescWidth = 260f;
    private const float kExportLayerWidth = 110f;
    private const int kExportMinRows = 30;   // 列表至少撑这么多行高
    private const string kDefaultCsvName = "UI跳转ID表";   // 不带后缀，后缀由导出格式决定

    void DrawExportToolbar(List<UIItem> rows, HashSet<int> dupIds)
    {
        const float h = 28f;
        EditorGUILayout.BeginHorizontal(ToolbarRowStyle, GUILayout.Height(h + 10f));

        GUILayout.Label("搜索", ExportSubStyle, GUILayout.Width(40), GUILayout.Height(h));
        _exportSearch = EditorGUILayout.TextField(_exportSearch, ExportFieldStyle,
            GUILayout.Width(220), GUILayout.Height(h));
        if (string.IsNullOrEmpty(_exportSearch))
        {
            DrawFieldHint("输入 ID 或界面名");
        }
        if (!string.IsNullOrEmpty(_exportSearch) &&
            GUILayout.Button("×", ExportBtnStyle, GUILayout.Width(28), GUILayout.Height(h)))
        {
            _exportSearch = "";
            GUI.FocusControl(null);
        }

        GUILayout.Space(14);
        GUILayout.Label($"共 {rows.Count} 个界面", ExportNameStyle, GUILayout.Height(h));

        if (dupIds.Count > 0)
        {
            Color c0 = GUI.color;
            GUI.color = new Color(1f, 0.45f, 0.4f);
            GUILayout.Label($"⚠ {dupIds.Count} 个重复ID", ExportNameStyle, GUILayout.Height(h));
            GUI.color = c0;
        }

        GUILayout.FlexibleSpace();
        EditorGUILayout.EndHorizontal();

        DrawExportActionRow(rows, h);
    }

    /// <summary>导出路径 + 两个导出按钮，单独一行。路径可以直接手填，也可以点「浏览」选。</summary>
    void DrawExportActionRow(List<UIItem> rows, float h)
    {
        EditorGUILayout.BeginHorizontal(ToolbarRowStyle, GUILayout.Height(h + 10f));

        GUILayout.Label("格式", ExportSubStyle, GUILayout.Width(36), GUILayout.Height(h));
        EditorGUI.BeginChangeCheck();
        var picked = (ExportFormat)EditorGUILayout.Popup((int)exportFormat, kExportFormatNames,
            ExportPopupStyle, GUILayout.Width(190), GUILayout.Height(h));
        if (EditorGUI.EndChangeCheck())
        {
            exportFormat = picked;
            //换格式就把路径后缀跟着换掉，省得选了 Excel 还存成 .csv
            if (!string.IsNullOrEmpty(csvExportPath))
            {
                csvExportPath = Path.ChangeExtension(csvExportPath, ExtOf(exportFormat));
            }
            SaveExportPrefs();
        }

        GUILayout.Space(10);
        GUILayout.Label("导出到", ExportSubStyle, GUILayout.Width(52), GUILayout.Height(h));

        EditorGUI.BeginChangeCheck();
        string typed = EditorGUILayout.TextField(csvExportPath, ExportFieldStyle, GUILayout.Height(h));
        if (EditorGUI.EndChangeCheck())
        {
            csvExportPath = typed;
            SaveExportPrefs();   // 改完立刻记住，不用点保存配置
        }
        if (string.IsNullOrEmpty(csvExportPath))
        {
            DrawFieldHint("可直接粘贴/手填完整路径，留空则导出时弹窗选择");
        }

        if (GUILayout.Button(new GUIContent("浏览…", "不想手敲就用系统对话框选"),
                ExportBtnStyle, GUILayout.Width(70), GUILayout.Height(h)))
        {
            string chosen = AskExportPath();
            if (!string.IsNullOrEmpty(chosen)) { csvExportPath = chosen; SaveExportPrefs(); GUI.FocusControl(null); }
        }

        GUILayout.Space(12);
        if (GUILayout.Button(new GUIContent("复制到剪贴板",
                "按制表符分隔复制全部行，直接粘进 Excel / 飞书表格就是两列"),
                ExportBtnStyle, GUILayout.Width(130), GUILayout.Height(h)))
        {
            CopyJumpIdTable(rows);
        }
        GUILayout.Space(8);
        if (GUILayout.Button(new GUIContent("导出",
                "按左边选的格式写到左边那个路径。路径空着就弹对话框让你选"),
                ExportBtnStyle, GUILayout.Width(80), GUILayout.Height(h)))
        {
            ExportJumpIdTable(rows);
        }
        GUILayout.Space(4);

        EditorGUILayout.EndHorizontal();
    }

    /// <summary>
    /// 在刚画完的输入框里叠一行灰字提示（框是空的时候）。
    /// 必须在 Repaint 阶段画，GetLastRect 在别的事件里拿到的是脏数据。
    /// </summary>
    void DrawFieldHint(string hint)
    {
        if (Event.current.type != EventType.Repaint) { return; }
        Rect r = GUILayoutUtility.GetLastRect();
        r.xMin += 8;
        Color c0 = GUI.contentColor;
        GUI.contentColor = new Color(1f, 1f, 1f, 0.35f);
        GUI.Label(r, hint, ExportHintStyle);
        GUI.contentColor = c0;
    }

    /// <summary>取路径所在目录。路径是手填的，可能半截或者根本不合法，这里兜住不让对话框抛异常。</summary>
    static string SafeDirOf(string path)
    {
        if (string.IsNullOrEmpty(path)) { return ""; }
        try
        {
            string dir = Path.GetDirectoryName(path);
            return Directory.Exists(dir) ? dir : "";
        }
        catch { return ""; }
    }

    void DrawExportHeader()
    {
        Rect r = EditorGUILayout.BeginHorizontal(GUILayout.Height(26f));
        if (Event.current.type == EventType.Repaint)
        {
            EditorGUI.DrawRect(r, new Color(1f, 1f, 1f, 0.06f));
        }

        GUILayout.Space(10);
        GUILayout.Label("跳转ID", ExportHeadStyle, GUILayout.Width(kExportIdWidth));
        GUILayout.Label("脚本类名（按类型打开界面用）", ExportHeadStyle, GUILayout.Width(kExportNameWidth));
        GUILayout.Label("备注", ExportHeadStyle, GUILayout.Width(kExportDescWidth));
        GUILayout.Label("所属层级", ExportHeadStyle, GUILayout.Width(kExportLayerWidth));
        GUILayout.Label("预制体路径", ExportHeadStyle);
        EditorGUILayout.EndHorizontal();
    }

    void DrawExportRow(UIItem item, int index, bool duplicated)
    {
        Rect rowRect = EditorGUILayout.BeginHorizontal(GUILayout.Height(kExportRowHeight));

        //隔行底色，列多了光靠间距容易看串行
        if (Event.current.type == EventType.Repaint && index % 2 == 1)
        {
            EditorGUI.DrawRect(rowRect, new Color(1f, 1f, 1f, 0.03f));
        }

        GUILayout.Space(10);

        //ID / 脚本类型 / 路径三列都用 SelectableLabel：可以直接划选 Ctrl+C，
        //不用再为了复制一个ID 去开导出或剪贴板
        Color c0 = GUI.contentColor;
        GUI.contentColor = duplicated ? new Color(1f, 0.45f, 0.4f) : kJumpIdColor;
        EditorGUILayout.SelectableLabel(item.jumpId.ToString(), ExportIdStyle,
            GUILayout.Width(kExportIdWidth), GUILayout.Height(kExportRowHeight));
        GUI.contentColor = c0;

        EditorGUILayout.SelectableLabel(item.prefabName + "_Temp", ExportNameStyle,
            GUILayout.Width(kExportNameWidth), GUILayout.Height(kExportRowHeight));
        //行内不加 tooltip：SelectableLabel 要靠鼠标划选，挂提示会干扰

        //备注这列也可划选复制，策划要的就是这一列
        EditorGUILayout.SelectableLabel(string.IsNullOrEmpty(item.desc) ? "—" : item.desc.Replace("\n", " "),
            string.IsNullOrEmpty(item.desc) ? ExportSubStyle : ExportNameStyle,
            GUILayout.Width(kExportDescWidth), GUILayout.Height(kExportRowHeight));

        GUILayout.Label(GetLayerName(item.uiLayer), ExportSubStyle,
            GUILayout.Width(kExportLayerWidth), GUILayout.Height(kExportRowHeight));

        EditorGUILayout.SelectableLabel(item.prefabPath, ExportSubStyle, GUILayout.Height(kExportRowHeight));

        //路径那列已经被划选占用，定位单独给个按钮
        if (GUILayout.Button(new GUIContent("定位", "在 Project 里选中这个预制体"),
                ExportBtnStyle, GUILayout.Width(50), GUILayout.Height(kExportRowHeight - 4)))
        {
            var obj = AssetDatabase.LoadAssetAtPath<GameObject>(item.prefabPath);
            if (obj != null) { EditorGUIUtility.PingObject(obj); Selection.activeObject = obj; }
        }
        GUILayout.Space(6);

        EditorGUILayout.EndHorizontal();

        //重复ID 整行描个红框，光靠数字变色在满屏文字里不够显眼
        if (duplicated && Event.current.type == EventType.Repaint)
        {
            DrawRectOutline(rowRect, new Color(1f, 0.35f, 0.3f, 0.9f));
        }
    }

    static void DrawRectOutline(Rect r, Color c)
    {
        EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 1), c);
        EditorGUI.DrawRect(new Rect(r.x, r.yMax - 1, r.width, 1), c);
        EditorGUI.DrawRect(new Rect(r.x, r.y, 1, r.height), c);
        EditorGUI.DrawRect(new Rect(r.xMax - 1, r.y, 1, r.height), c);
    }

    /// <summary>制表符分隔，直接粘进表格软件就会自动分列。</summary>
    void CopyJumpIdTable(List<UIItem> rows)
    {
        var sb = new StringBuilder("跳转ID\t界面名\t备注\n");
        foreach (var it in rows)
        {
            sb.AppendLine($"{it.jumpId}\t{Flatten(it.prefabName)}\t{Flatten(it.desc ?? "")}");
        }
        EditorGUIUtility.systemCopyBuffer = sb.ToString();
        ShowNotification(new GUIContent($"✓ 已复制 {rows.Count} 行"));
    }

    //四种格式共用的表头和取值，改列只改这两处
    private static readonly string[] kExportHeaders = { "跳转ID", "界面名", "备注", "脚本类名", "所属层级" };

    string[] ExportCells(UIItem it) =>
        new[] { it.jumpId.ToString(), it.prefabName, it.desc ?? "", it.prefabName + "_Temp", GetLayerName(it.uiLayer) };

    // 导出路径和格式存 EditorPrefs，不进 UIConfig.json。两个原因：
    //   1. 那是台绝对路径（C:\Users\某人\桌面\...），json 跟着仓库走，存进去等于把自己的桌面路径
    //      推给所有人，每人改一次就是一次无意义的冲突；
    //   2. EditorPrefs 是改完立刻生效，不用点「保存配置」才留得下。
    // 键里带项目路径：同一台机器开多个工程，各记各的。
    static string ExportPrefKey(string name) =>
        $"NRFramework.UIManager.{name}.{Application.dataPath.GetHashCode():X}";

    void LoadExportPrefs()
    {
        csvExportPath = EditorPrefs.GetString(ExportPrefKey("ExportPath"), "");
        exportFormat = (ExportFormat)Mathf.Clamp(
            EditorPrefs.GetInt(ExportPrefKey("ExportFormat"), 0), 0, kExportFormatNames.Length - 1);
    }

    void SaveExportPrefs()
    {
        EditorPrefs.SetString(ExportPrefKey("ExportPath"), csvExportPath ?? "");
        EditorPrefs.SetInt(ExportPrefKey("ExportFormat"), (int)exportFormat);
    }

    string AskExportPath()
    {
        string cur = csvExportPath == null ? "" : csvExportPath.Trim();
        string file = string.IsNullOrEmpty(cur) ? kDefaultCsvName : Path.GetFileNameWithoutExtension(cur);
        return EditorUtility.SaveFilePanel("导出跳转ID 表", SafeDirOf(cur), file, ExtOf(exportFormat));
    }

    void ExportJumpIdTable(List<UIItem> rows)
    {
        //路径手填为主：填了就直接写，不再弹对话框打断。空着（或填了个不存在的目录）才弹
        string path = csvExportPath == null ? "" : csvExportPath.Trim();
        if (string.IsNullOrEmpty(path) || !Directory.Exists(SafeDirOf(path)))
        {
            path = AskExportPath();
            if (string.IsNullOrEmpty(path)) { return; }
        }

        //后缀以格式为准：手填时写错后缀，或者改完格式没改路径，都在这儿纠正
        string want = "." + ExtOf(exportFormat);
        if (!path.EndsWith(want, StringComparison.OrdinalIgnoreCase))
        {
            path = Path.ChangeExtension(path, ExtOf(exportFormat));
        }

        try
        {
            switch (exportFormat)
            {
                case ExportFormat.Txt:   WriteTxt(path, rows);   break;
                case ExportFormat.Json:  WriteJson(path, rows);  break;
                case ExportFormat.Excel: WriteXlsx(path, rows);  break;
                default:                 WriteCsv(path, rows);   break;
            }
        }
        catch (Exception e)
        {
            Debug.LogError($"[UI管理器] 导出失败：{path}\n{e}");
            EditorUtility.DisplayDialog("导出失败", $"写文件出错，详见 Console：\n{e.Message}", "确定");
            return;
        }

        csvExportPath = path;
        SaveExportPrefs();   //导过一次就记住，下次打开窗口直接点导出
        AssetDatabase.Refresh();
        Debug.Log($"[UI管理器] 已导出 {rows.Count} 条跳转ID 到 {path}");
        ShowNotification(new GUIContent($"✓ 已导出 {rows.Count} 条"));
        EditorUtility.RevealInFinder(path);
    }

    void WriteCsv(string path, List<UIItem> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", kExportHeaders));
        foreach (var it in rows) { sb.AppendLine(string.Join(",", ExportCells(it).Select(Csv))); }
        //带 BOM 的 UTF-8：不带的话 Excel 会按本地编码猜，中文全是乱码
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    void WriteTxt(string path, List<UIItem> rows)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join("\t", kExportHeaders));
        //制表符分隔，字段里混进制表符/换行会把列冲乱，换成空格
        foreach (var it in rows)
        {
            sb.AppendLine(string.Join("\t", ExportCells(it).Select(Flatten)));
        }
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    void WriteJson(string path, List<UIItem> rows)
    {
        //手写而不是 JsonUtility：它不支持根节点是数组，包一层 wrapper 反而给读的人添麻烦
        var sb = new StringBuilder("[\n");
        for (int i = 0; i < rows.Count; i++)
        {
            var it = rows[i];
            sb.Append("  {")
              .Append($"\"jumpId\": {it.jumpId}, ")
              .Append($"\"name\": \"{Esc(it.prefabName)}\", ")
              .Append($"\"desc\": \"{Esc(it.desc ?? "")}\", ")
              .Append($"\"type\": \"{Esc(it.prefabName + "_Temp")}\", ")
              .Append($"\"layer\": {it.uiLayer}, ")
              .Append($"\"layerName\": \"{Esc(GetLayerName(it.uiLayer))}\", ")
              .Append($"\"path\": \"{Esc(it.prefabPath)}\"")
              .Append('}')
              .AppendLine(i == rows.Count - 1 ? "" : ",");
        }
        sb.Append(']');
        File.WriteAllText(path, sb.ToString(), new UTF8Encoding(true));
    }

    /// <summary>
    /// 最小化的 xlsx。xlsx 就是个 zip，里面几个固定的 XML part，
    /// 为了导张两列的表去引 EPPlus / NPOI 不值当。
    /// 字符串走 inlineStr，省掉 sharedStrings 那个 part。
    /// </summary>
    void WriteXlsx(string path, List<UIItem> rows)
    {
        var sheet = new StringBuilder();
        sheet.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>")
             .Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">")
             .Append("<cols>")
             .Append("<col min=\"1\" max=\"1\" width=\"12\" customWidth=\"1\"/>")
             .Append("<col min=\"2\" max=\"2\" width=\"22\" customWidth=\"1\"/>")
             .Append("<col min=\"3\" max=\"3\" width=\"34\" customWidth=\"1\"/>")
             .Append("<col min=\"4\" max=\"4\" width=\"24\" customWidth=\"1\"/>")
             .Append("<col min=\"5\" max=\"5\" width=\"14\" customWidth=\"1\"/>")
             .Append("</cols><sheetData>");

        sheet.Append("<row r=\"1\">");
        for (int c = 0; c < kExportHeaders.Length; c++) { sheet.Append(StrCell(c, 1, kExportHeaders[c])); }
        sheet.Append("</row>");

        for (int r = 0; r < rows.Count; r++)
        {
            int rowNum = r + 2;
            var cells = ExportCells(rows[r]);
            sheet.Append($"<row r=\"{rowNum}\">");
            //第一列是ID，写成数字，表格里才能按它排序和查找
            sheet.Append($"<c r=\"A{rowNum}\"><v>{rows[r].jumpId}</v></c>");
            for (int c = 1; c < cells.Length; c++) { sheet.Append(StrCell(c, rowNum, cells[c])); }
            sheet.Append("</row>");
        }
        sheet.Append("</sheetData></worksheet>");

        using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
        {
            AddEntry(zip, "[Content_Types].xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\">" +
                "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>" +
                "<Default Extension=\"xml\" ContentType=\"application/xml\"/>" +
                "<Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/>" +
                "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>" +
                "</Types>");

            AddEntry(zip, "_rels/.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument\" Target=\"xl/workbook.xml\"/>" +
                "</Relationships>");

            AddEntry(zip, "xl/workbook.xml",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" " +
                "xmlns:r=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships\">" +
                "<sheets><sheet name=\"跳转ID\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");

            AddEntry(zip, "xl/_rels/workbook.xml.rels",
                "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>" +
                "<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">" +
                "<Relationship Id=\"rId1\" Type=\"http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet\" Target=\"worksheets/sheet1.xml\"/>" +
                "</Relationships>");

            AddEntry(zip, "xl/worksheets/sheet1.xml", sheet.ToString());
        }
    }

    static void AddEntry(ZipArchive zip, string name, string content)
    {
        //写全限定名：UnityEngine 下也有个 CompressionLevel，不限定会 CS0104 二义
        var entry = zip.CreateEntry(name, System.IO.Compression.CompressionLevel.Optimal);
        using (var w = new StreamWriter(entry.Open(), new UTF8Encoding(false)))
        {
            w.Write(content);
        }
    }

    /// <summary>inlineStr 单元格。列号 0 = A。</summary>
    static string StrCell(int col, int row, string text)
    {
        string name = ((char)('A' + col)).ToString() + row;
        return $"<c r=\"{name}\" t=\"inlineStr\"><is><t xml:space=\"preserve\">{Xml(text)}</t></is></c>";
    }

    /// <summary>CSV 字段转义：含逗号/引号/换行的要整体加引号，里面的引号写成两个。</summary>
    static string Csv(string s)
    {
        if (string.IsNullOrEmpty(s)) { return ""; }
        if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) { return s; }
        return "\"" + s.Replace("\"", "\"\"") + "\"";
    }

    static string Flatten(string s) =>
        string.IsNullOrEmpty(s) ? "" : s.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');

    static string Esc(string s) =>
        string.IsNullOrEmpty(s) ? "" :
        s.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r").Replace("\t", "\\t");

    static string Xml(string s) =>
        string.IsNullOrEmpty(s) ? "" :
        s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

    // 辅助函数：获取变量名（保持与预制体名称相同，移除文件扩展名）
    string GetVariableName(string prefabName)
    {
        // 移除 .prefab 扩展名
        if (prefabName.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
        {
            prefabName = prefabName.Substring(0, prefabName.Length - 7);
        }

        // 保持原样，不大写化
        return prefabName;
    }

}
#endif
