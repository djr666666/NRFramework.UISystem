// ===========================================
// 自动生成的UI路径常量类
// 生成时间: 2026-12-10 23:35:07
// 总数量: 5
// ===========================================

using System.Collections.Generic;

public static class UIPathConstants
{

    // ===== UI层级定义 ===== //
    public enum UILayer
    {
        /// <summary>
        /// 世界场景层
        /// </summary>
        WorldScene = 0,
        /// <summary>
        /// 世界物体层
        /// </summary>
        WorldObject = 1,
        /// <summary>
        /// 世界特效层
        /// </summary>
        WorldEffect = 2,
        /// <summary>
        /// 拖拽层
        /// </summary>
        DragLayer = 3,
        /// <summary>
        /// 主界面层
        /// </summary>
        MainLayer = 4,
        /// <summary>
        /// 全屏界面层
        /// </summary>
        ScreenLayer = 5,
        /// <summary>
        /// 模态弹窗层
        /// </summary>
        ModalLayer = 6,
        /// <summary>
        /// 普通弹窗层
        /// </summary>
        PopLayer = 7,
        /// <summary>
        /// 新手引导层
        /// </summary>
        GuideLayer = 8,
        /// <summary>
        /// 顶层通知
        /// </summary>
        TopLayer = 9,
        /// <summary>
        /// 加载界面层
        /// </summary>
        LoadingLayer = 10,
        /// <summary>
        /// 鼠标光标层
        /// </summary>
        CursorLayer = 11,
    }

    // ===== 主界面层 (4) ===== //

    /// <summary>
    /// Ui_TEST_1
    /// 路径: Assets/Prefabs/Ui_TEST_1.prefab
    /// 层级: 主界面层
    /// 层级值: 4
    /// 序号: 1100  厚度: 0  (占用 1100~1100)
    /// 跳转ID: 10000
    /// </summary>
    public const string Ui_TEST_1_UIPanel = "Assets/Prefabs/Ui_TEST_1.prefab";
    public const int Ui_TEST_1_UIlayer = 4;
    public const int Ui_TEST_1_Order = 1100;
    public const int Ui_TEST_1_Thickness = 0;
    public const int Ui_TEST_1_JumpId = 10000;

    /// <summary>
    /// Ui_TEST_4
    /// 路径: Assets/Prefabs/Ui_TEST_4.prefab
    /// 层级: 主界面层
    /// 层级值: 4
    /// 序号: 1101  厚度: 0  (占用 1101~1101)
    /// 跳转ID: 10003
    /// </summary>
    public const string Ui_TEST_4_UIPanel = "Assets/Prefabs/Ui_TEST_4.prefab";
    public const int Ui_TEST_4_UIlayer = 4;
    public const int Ui_TEST_4_Order = 1101;
    public const int Ui_TEST_4_Thickness = 0;
    public const int Ui_TEST_4_JumpId = 10003;

    /// <summary>
    /// Ui_TEST_3
    /// 路径: Assets/Prefabs/Ui_TEST_3.prefab
    /// 层级: 主界面层
    /// 层级值: 4
    /// 序号: 1102  厚度: 0  (占用 1102~1102)
    /// 跳转ID: 10002
    /// </summary>
    public const string Ui_TEST_3_UIPanel = "Assets/Prefabs/Ui_TEST_3.prefab";
    public const int Ui_TEST_3_UIlayer = 4;
    public const int Ui_TEST_3_Order = 1102;
    public const int Ui_TEST_3_Thickness = 0;
    public const int Ui_TEST_3_JumpId = 10002;

    /// <summary>
    /// Ui_TEST_5
    /// 路径: Assets/Prefabs/Ui_TEST_5.prefab
    /// 层级: 主界面层
    /// 层级值: 4
    /// 序号: 1103  厚度: 2  (占用 1103~1105)
    /// 跳转ID: 10004
    /// </summary>
    public const string Ui_TEST_5_UIPanel = "Assets/Prefabs/Ui_TEST_5.prefab";
    public const int Ui_TEST_5_UIlayer = 4;
    public const int Ui_TEST_5_Order = 1103;
    public const int Ui_TEST_5_Thickness = 2;
    public const int Ui_TEST_5_JumpId = 10004;

    /// <summary>
    /// Ui_TEST_2
    /// 路径: Assets/Prefabs/Ui_TEST_2.prefab
    /// 层级: 主界面层
    /// 层级值: 4
    /// 序号: 1106  厚度: 0  (占用 1106~1106)
    /// 跳转ID: 10001
    /// </summary>
    public const string Ui_TEST_2_UIPanel = "Assets/Prefabs/Ui_TEST_2.prefab";
    public const int Ui_TEST_2_UIlayer = 4;
    public const int Ui_TEST_2_Order = 1106;
    public const int Ui_TEST_2_Thickness = 0;
    public const int Ui_TEST_2_JumpId = 10001;


    // ===== UI路径字典 ===== //
    public static readonly Dictionary<string, string> UIPathDictionary = new Dictionary<string, string>()
    {
            { "Ui_TEST_1", Ui_TEST_1_UIPanel },
            { "Ui_TEST_4", Ui_TEST_4_UIPanel },
            { "Ui_TEST_3", Ui_TEST_3_UIPanel },
            { "Ui_TEST_5", Ui_TEST_5_UIPanel },
            { "Ui_TEST_2", Ui_TEST_2_UIPanel }
    };

    // ===== UI层级字典 ===== //
    public static readonly Dictionary<string, UILayer> UILayerDictionary = new Dictionary<string, UILayer>()
    {
            { "Ui_TEST_1", UILayer.MainLayer },
            { "Ui_TEST_4", UILayer.MainLayer },
            { "Ui_TEST_3", UILayer.MainLayer },
            { "Ui_TEST_5", UILayer.MainLayer },
            { "Ui_TEST_2", UILayer.MainLayer }
    };

    // ===== UI 信息（路径 + 层级 + 序号 + 厚度 + 跳转ID） ===== //
    public readonly struct UIInfo
    {
        /// <summary>预制体名，也是 xxx_Temp 逻辑类去掉后缀的部分</summary>
        public readonly string name;
        public readonly string path;
        /// <summary>层级下标，拿去索引 Game.Instance.uiRoots</summary>
        public readonly int layer;
        /// <summary>根 Canvas 的 sortingOrder</summary>
        public readonly int order;
        public readonly int thickness;
        public readonly int jumpId;

        public UIInfo(string name, string path, int layer, int order, int thickness, int jumpId)
        {
            this.name = name; this.path = path; this.layer = layer;
            this.order = order; this.thickness = thickness; this.jumpId = jumpId;
        }
    }

    /// <summary>按预制体名查。代码里知道要开哪个界面时用这个。</summary>
    public static readonly Dictionary<string, UIInfo> UIInfoDictionary = new Dictionary<string, UIInfo>()
    {
            { "Ui_TEST_1", new UIInfo("Ui_TEST_1", Ui_TEST_1_UIPanel, Ui_TEST_1_UIlayer, Ui_TEST_1_Order, Ui_TEST_1_Thickness, Ui_TEST_1_JumpId) },
            { "Ui_TEST_4", new UIInfo("Ui_TEST_4", Ui_TEST_4_UIPanel, Ui_TEST_4_UIlayer, Ui_TEST_4_Order, Ui_TEST_4_Thickness, Ui_TEST_4_JumpId) },
            { "Ui_TEST_3", new UIInfo("Ui_TEST_3", Ui_TEST_3_UIPanel, Ui_TEST_3_UIlayer, Ui_TEST_3_Order, Ui_TEST_3_Thickness, Ui_TEST_3_JumpId) },
            { "Ui_TEST_5", new UIInfo("Ui_TEST_5", Ui_TEST_5_UIPanel, Ui_TEST_5_UIlayer, Ui_TEST_5_Order, Ui_TEST_5_Thickness, Ui_TEST_5_JumpId) },
            { "Ui_TEST_2", new UIInfo("Ui_TEST_2", Ui_TEST_2_UIPanel, Ui_TEST_2_UIlayer, Ui_TEST_2_Order, Ui_TEST_2_Thickness, Ui_TEST_2_JumpId) }
    };

    /// <summary>按跳转ID 查。策划表里配的跳转、红点、引导指向走这个。</summary>
    public static readonly Dictionary<int, UIInfo> UIInfoByJumpId = new Dictionary<int, UIInfo>()
    {
            { Ui_TEST_1_JumpId, new UIInfo("Ui_TEST_1", Ui_TEST_1_UIPanel, Ui_TEST_1_UIlayer, Ui_TEST_1_Order, Ui_TEST_1_Thickness, Ui_TEST_1_JumpId) },
            { Ui_TEST_4_JumpId, new UIInfo("Ui_TEST_4", Ui_TEST_4_UIPanel, Ui_TEST_4_UIlayer, Ui_TEST_4_Order, Ui_TEST_4_Thickness, Ui_TEST_4_JumpId) },
            { Ui_TEST_3_JumpId, new UIInfo("Ui_TEST_3", Ui_TEST_3_UIPanel, Ui_TEST_3_UIlayer, Ui_TEST_3_Order, Ui_TEST_3_Thickness, Ui_TEST_3_JumpId) },
            { Ui_TEST_5_JumpId, new UIInfo("Ui_TEST_5", Ui_TEST_5_UIPanel, Ui_TEST_5_UIlayer, Ui_TEST_5_Order, Ui_TEST_5_Thickness, Ui_TEST_5_JumpId) },
            { Ui_TEST_2_JumpId, new UIInfo("Ui_TEST_2", Ui_TEST_2_UIPanel, Ui_TEST_2_UIlayer, Ui_TEST_2_Order, Ui_TEST_2_Thickness, Ui_TEST_2_JumpId) }
    };

}
