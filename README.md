### 源作者链接
- [UINRFramwork文档](https://blog.csdn.net/NRatel/article/details/127902181)
- [gitHub原工程链接](https://github.com/NRatel/NRFramework.UI)

# NRFramework.UISystem

一套基于 [NRFramework.UI](https://github.com/NRatel/NRFramework.UI) **扩展** 的 Unity UI 框架，
提供 **可配置层级管理 + 面板/组件生命周期 + 代码自动生成 + UI 编辑器体检工具**，面板/组件加载 **全异步**。
资源走 YooAsset，配置支持本地编辑器 + Luban 双通道。

---

## 🆕 相对原框架（NRFramework.UI）新增 / 增强

> 底层基于 [NRFramework.UI](https://github.com/NRatel/NRFramework.UI)。**用过原版的开发者看这一节，就知道这个扩展版多了什么** —— 在其上**改了底层源码 + 加了新功能**：

**▸ 改底层源码**
- **UI 加载完全改为异步**：`IUIResLoader.LoadPrefabAsync` + 回调式 `CreatePanelAsync`（`Action<bool success, T panel>`，成功才拿到实例），优化卡顿、天然对接 YooAsset / Addressables。编辑器默认加载器同步 + 立即回调，开发期无感。（Widget 不走这条，它是界面里的子物体，见「Widget 用法」）
- **大型项目层级设计可配**：层级从写死改成 `UILayerConfig`(ScriptableObject)，默认 12 层开箱即用，也可按需增 / 减 / 改层 + UI 管理器「🔄 刷新层级」。

**▸ 新增功能**
- **UI 管理器编辑器**：扫描 / 索引 / 管理所有界面，初始化 UI 预制体节点，并做 **批次(估 & 实测) / 内存 / RaycastTarget 三项体检**。
- **面板叠放顺序可视化管理**：同层拖动 / ▲▼ 排序，`sortingOrder` 全自动推导，厚度双向同步到预制体，越界与抢号标红；生成常量时一并产出 `_Order` / `_Thickness` / `_JumpId`。
- **跳转ID + 备注**：每个界面一个永不变的跳转 ID（策划配表用）和一句人话备注（说明这是什么界面），可导出成 CSV / TXT / JSON / Excel 给策划。
- **多个 cloneWidget 动态加载生成**。
- **商业化功能接口**。
- **代码定位 + 改名刷新**：一键定位到界面代码；改预制体名字自动刷新对应脚本名字，代码复用。
- **判断 UI 是否展开**（`IsPanelOpened` / `ExistPanel`）。
- **一键导出绑定代码**（预制体标记节点 → 生成 Base 类，自动绑 `m_xxx` 字段和事件）、一键配置对象元素（数据与 UI 逻辑分离）。
- **查询脚本**
- **修改预制体名字可以可以快捷更新脚本名称，UI管理器也增加修改名字刷新功能**
  
**▸ 沿用原框架**
- 本地操作 + Luban 导表双通道配置（以本地 UI 编辑器为主，两种可结合使用）。
- 多 root UI 组管理；面板 / 组件统一生命周期（Create → BindComps → Created → Enable → Destroy）；焦点 & ESC 返回自动管理。

---

## 🧩 环境依赖
- Unity（UGUI）
- **YooAsset**（**可选**，生产环境资源加载）—— 加载已抽成 `IUIResLoader` 接口，编辑器默认走 AssetDatabase，**不接 YooAsset 也能直接跑**；上线 / 打包前再按需接（见「换资源加载器」）。
- **Luban**（可选，配表导出）
- **HybridCLR**（可选，热更）


## 📦 安装 / 引入

**作为 UPM 包引入到你的项目**（推荐：只读、可升级、不污染你的 Assets）：

Unity 菜单 `Window ▸ Package Manager` → 左上 `+` → `Add package from git URL...` → 粘贴：
```
https://github.com/djr666666/NRFramework.UISystem.git?path=/Assets/UINRFramework/NRFramework#v1.6.0
```
或直接在你项目的 `Packages/manifest.json` 的 `dependencies` 里加一行：
```json
"com.nrframework.uisystem": "https://github.com/djr666666/NRFramework.UISystem.git?path=/Assets/UINRFramework/NRFramework#v1.6.0"
```
**已安装的项目升级到 v1.6.0**，请将 `Packages/manifest.json` 中已有的 `com.nrframework.uisystem` 地址替换为上面的完整 URL，保存后回到 Unity。固定旧标签的项目需要更新标签才能拉取新版。

本版新增 UI 面板自动检测。团队共用 `UIConfig.json` 时建议一起升级，详见[更新日志](Assets/UINRFramework/NRFramework/CHANGELOG.md)。

> **前提**：本机装了 **Git**（UPM 拉 git 包依赖系统 git，没装会报 `Cannot find git`）。资源加载默认走编辑器 AssetDatabase 即可跑，**YooAsset 是可选项**，上线 / 打包前再按需接（见「换资源加载器」）。
>


## 🧩 一 环境配置

### 菜单在哪

所有入口都在菜单栏顶层的 **`NRFramework`** 下，按接入顺序从上往下排，**都是一级菜单、点一下就到**：

| | 菜单项 | 做什么 |
|---|---|---|
| 1 | **生成 EditorSetting** | 建 / 定位路径配置（代码导出路径、预制体路径） |
| 2 | **生成 UILayerConfig** | 建默认 12 层的层级配置 |
| 3 | **生成 GGame** | 把启动预制体拷到 `Assets/Resources/` |
| 4 | **打开 UI 编辑器** | UI 管理器主窗口 |
| 5 | **整理框架文件** | 从老位置搬运生成物，1.4.x 升上来时用一次 |

> 1.5.0 之前这些命令散在 `Tools ▸ NRFramework` 下，且菜单名里带了 `Assets/Resources` —— Unity 把 `/` 当子菜单分隔符，于是被拆成好几级，点一个命令要往右翻两层。现在落点只在弹窗里说明，菜单名里不出现路径。

- **引入UPM包以后会自动生成EditorSetting在你的Assts路径下**
- **Generated Base UI Root Dir**（代码导出 base 路径配置）
- **Generated Temp UI Root Dir**（代码导出 Temp 路径配置）
- **UI Prefab Root Dir**（存放 UI 预制体路径）
> 📸 ![打开UI编辑器](Assets/Image/环境配置pro_1.png)

### 框架在你工程里落的文件

`EditorSetting.asset` 的所在目录就是框架的落脚点（默认 `Assets/NRFramework/`），其余生成物都挂在它下面。
**把整个目录挪到别处也不会失联** —— 框架按 `EditorSetting.asset` 的实际位置推算，不认死路径。

| 文件 | 位置 | 是什么 |
|---|---|---|
| `EditorSetting.asset` | `Assets/NRFramework/` | 路径配置，首次用到时自动生成 |
| `UIConfig.json` | `Assets/NRFramework/` | UI 管理器的主数据：层级 / 序号 / 备注 / 跳转ID |
| `path_config.json` | `Assets/NRFramework/` | 扫描路径设置 |
| `UIPath.cs` | `Assets/NRFramework/` | 生成的 `UIPathConstants` 常量类 |
| `UILayerConfig.asset` | `Assets/NRFramework/Resources/` | 层级配置，**必须在某个 `Resources/` 下**（运行时 `Resources.Load` 读） |
| `GGame.prefab` | `Assets/Resources/` | 启动预制体，同样走 `Resources.Load`（见「GGame 约定」） |

前三份是**纯编辑器数据**（`File.ReadAllText` 直读，不经 `Resources.Load`），所以不放 `Resources` —— 放进去只会被原样打进包体，`UIPath.cs` 还是个脚本。
`UILayerConfig` 确实要被运行时读，但 Unity 下**所有 `Resources` 目录是合并的**，放在框架自己的 `Resources` 子目录里 `Resources.Load("UILayerConfig")` 照样读得到，不必占用你的 `Assets/Resources`。

> **从 1.4.x 升级**：老版本把这四份全写死在 `Assets/Resources/` 下。打开一次 UI 编辑器会自动搬到上表的位置（用 `MoveAsset`，GUID 和 .meta 都保住，配置不丢），也可以手动点菜单 `NRFramework ▸ 整理框架文件`。两边同名文件都存在时不会自动搬，只打警告让你自己确认留哪份。
> 如果你给 `Assets/NRFramework/` 加过 asmdef，注意 `UIPath.cs` 会跟着进那个程序集 —— 业务代码引用不到 `UIPathConstants` 的话，把 EditorSetting 连同整个目录挪到没有 asmdef 的地方即可。

---
## 🧩 二 GGame配置
- **这是直接服务于架构层级和对象UI命名,初始化需要加载GGame**
- 菜单栏 `NRFramework ▸ 生成 GGame`，你可以理解为这是UI框架架构起点
- **规则不可变**
- **UICamera**--这是UI框架必须要的命名
- **UICancas**--这是UI框架画板必须要的命名
- 其他更多应用可以随意在这个预制体修改（例 ： 你可以直接把YOOASSET 示例加载进度条面板直接扔进来游戏启动会直接加载 GGame）
> 📸 ![打开UI编辑器](Assets/Image/GGame.png)

---
## 🗂️ 三 层级体系配置（UILayerConfig 可配置）

UI 层级是一份 **ScriptableObject**：`UILayerConfig`。放在**某个 `Resources/` 目录**下、命名 `UILayerConfig.asset`（一键生成会放到 `Assets/NRFramework/Resources/`）。`Game.Init()` 与 UI 管理器都读它；**没配置就用内置默认 12 层**（与原框架完全一致，老工程无痛升级）。**全工程只能有一份** —— 两份并存时运行时和编辑器各挑一份，层级会对不上。

### 约定（重要）
- `layers` 的**顺序 = 层级从低到高，下标就是「层级 id」**。业务里的 `uiRoots[id]`、生成的 `xxx_UIlayer` 常量都用这个下标。
- 每层 order 区间必须**递增、不重叠**。
- 每层字段：`name`（英文层名，不带下划线）/ `startOrder` / `endOrder` / `displayName`（编辑器里显示的中文名）/ `color`（编辑器色条 / chip 颜色）。

### 怎么配
1. **一键生成（推荐）**：菜单 `NRFramework ▸ 生成 UILayerConfig`，自动在 **`Assets/NRFramework/Resources/`**（即 `EditorSetting.asset` 同目录下的 `Resources` 子目录）生成一份**带默认 12 层**的 `UILayerConfig.asset`。工程里**任何位置**已有一份就不再创建 —— 两份并存时运行时和编辑器各挑一份，表现是「Inspector 里改了层级，运行起来没生效」。
2. 选中它，在 Inspector 里按需增 / 减 / 改层。（也可手动 `Assets ▸ Create ▸ NRFramework ▸ UILayerConfig` 建一份空的，再点右上角「⋮ ▸ 填入默认 12 层」。）
3. 增 / 减层建议**在末尾操作**（下标稳定，不会打乱已有界面的层级 id 和已生成常量）；改完到 UI 管理器点「🔄 刷新层级」同步。
> 📸 ![打开UI编辑器](Assets/Image/层级体系配置.png)

> 📸 ![打开UI编辑器](Assets/Image/层级体系配置_1.png)


> ⚠ **只推荐末尾增减层**。在中间插 / 删层会让后面所有层的下标（= 层级 id）整体错位，且值没越界时检测不到——需要重排界面层级并重新生成常量。层级是架构级配置，建议项目早期一次定好。

### 默认 12 层

| 层级 | id（下标） | 用途 | sortingOrder 段 |
|---|---|---|---|
| WorldScene | 0 | 场景UI：地图标记、地面特效 | 0–199 |
| WorldObject | 1 | 物体UI：血条、名字、NPC标识 | 200–399 |
| WorldEffect | 2 | 特效UI：伤害数字、BUFF图标 | 400–599 |
| DragLayer | 3 | 拖拽层 | 600–1099 |
| MainLayer | 4 | 主界面 HUD | 1100–1599 |
| ScreenLayer | 5 | 全屏功能界面 | 1600–2099 |
| ModalLayer | 6 | 模态对话框 | 2100–2599 |
| PopLayer | 7 | 普通弹窗 | 2600–3099 |
| GuideLayer | 8 | 新手引导 | 3100–3599 |
| TopLayer | 9 | 飘字/公告 | 3600–4099 |
| LoadingLayer | 10 | 加载界面 | 4100–4599 |
| CursorLayer | 11 | 鼠标/手势 | 4600–5099 |

> 三个世界层各 200 个号，其余各 500。面板实际占 `thickness + 1` 个号，所以一层能同时存在的面板数 ≈ 区间宽度 ÷ (thickness + 1)。`sortingOrder` 是 int，号段留宽不花任何运行时代价。

> 同层内多个面板的 sortingOrder 由 UI 管理器自动排，无需手填，详见「序号与厚度」一节。

---

## 🛠️ UI 管理器编辑器 · 详细用法

一个可视化面板：**扫描所有 UI 预制体 → 配层级 → 生成路径常量**，并对每个界面做**批次/内存/RaycastTarget 体检**，帮你日常管理和优化 UI。

### 打开
菜单栏 **NRFramework ▸ 打开 UI 编辑器**。打开窗口时自动检查扫描目录。窗口已经打开时，再点一次菜单也能检查新增，当前未保存的编辑会保留。项目资源变化后，切回窗口也会检查。

有新增时会短暂提示「发现 N 个新的 UI 预制体，已加入待确认层级」。没有新增时不弹窗。自动检查按 GUID 跳过已登记的面板，只对新识别的面板做静态体检。预制体需要在扫描路径内，且根节点挂有 `UIPanelBehaviour`。

自动检查只追加界面，**点「保存配置」才会写入新增项**。旧配置首次打开沿用原有的确认规则。保存为新版配置后，未确认的界面下次打开仍在待确认区。已有 v3 配置升级到 v4 时保留原来的序号和跳转 ID。

> 📸 ![打开UI编辑器](Assets/Image/打开UI编辑器.png)

---

### 一、界面分区总览
从上到下：**工具栏 → (设置面板) → 统计栏 → 待确认区 → 层级列表 → 底部按钮**。

> 📸 ![打开UI编辑器](Assets/Image/界面分区总览.png)

---

### 二、顶部工具栏
| 按钮 | 作用 |
|---|---|
| 🔍 **完整扫描** | 重新识别全部面板，更新改名或移动后的路径、清理已删除项、刷新静态体检，完成后自动保存配置 |
| 📂 **加载配置** | 重新读取已存的 UIConfig（手动点会浮层提示"已加载 N 个"）|
| 🔄 **刷新层级** | 重新读 `UILayerConfig`（改了层级配置后点它同步）；把层级被删 / 越界的界面丢回**待确认区**重认，避免生成常量时引用到不存在的层 |
| ⚙ **设置** | 展开/收起"扫描路径设置"面板（选中时蓝底高亮）|
| 🔎 **搜索** | 按名称/路径过滤 |
| **层级:** 开关 + 下拉 | 勾上后只显示选中的那一层 |
| **仅激活** | 只显示勾了激活的项 |
| **隐藏空层** | 收起没有内容的层，列表更聚焦 |
| 📋 **操作** | 下拉菜单：全部激活 / 全部禁用 / 重置层级 / 显示所有层级 |

> 窗口左侧是页签栏：**UI**（本节讲的全部内容）和**跳转ID 表**（见下一节）。

---

### 三、设置面板（点"设置"展开）
- **扫描路径**：可加多条(`+ 添加扫描路径`)、删除(🗑 红按钮)、从文件夹选择、保存、恢复默认。
- 改完点 **保存路径设置**。

> 📸 ![打开UI编辑器](Assets/Image/设置面板.png)

---

### 四、统计栏
- **总数 / 激活**(绿色) 数量。
- **彩色层级 chip**：每个非空层一个带色胶囊，**点击即筛选只看该层**。
- **图例**：`~估=静态预估  实=实测  XM=纹理运行内存  射线N=RaycastTarget开启数`。
- **▶ 当前帧总批次**(仅 Play 模式)：整个 Game 视图实时批次，实测的参考基准。

> 📸 ![打开UI编辑器](Assets/Image/统计栏.png)

---

### 五、待确认区（橙色/绿色，常驻顶部）
- **有新识别的界面时**(橙色 ⚠)：列出自动识别层级、还没人工确认的界面。
  - 点每行的绿色 **✓** 确认（层级猜对了），或**改层级下拉**（自动算确认）→ 移入正式层级分组。
- **没有待确认时**(绿色 ✓)：提示打开时会自动检查新增界面。需要重新检查全部面板时，点 **完整扫描**。

> 📸 ![打开UI编辑器](Assets/Image/待确认区域.png)
> 📸 ![打开UI编辑器](Assets/Image/待确认区域_1.png)

---

### 六、每行元素详解
一行 = 一个 UI 预制体，**占两行显示**：上面一行是可操作的配置 + 体检数据，下面一行是只读的跳转 ID 和完整路径。

| 元素 | 说明 |
|---|---|
| **左侧色条** | 该行所属层级的主题色（待确认=橙色）|
| **抓手**（三道横杠）| 按住拖动排序，松开在同层另一行上＝插到它前面；不能跨层拖 |
| ▲ / ▼ | 在本层内上移 / 下移一格，序号自动重排 |
| ☑ 勾选 | 是否**激活**(参与生成常量)；未激活整行置灰 |
| **名称**(可点) | 点一下打开预制体；悬停看层级 / 序号 / 厚度 / 路径 |
| **层级** 下拉 | 改这个界面的层级(染层级色)；换层会自动接到新层末尾 |
| **序号**（只读）| 该面板根 Canvas 的 `sortingOrder`。厚度 > 0 时显示占用区间，如 `1103 - 1105` |
| **厚度**（可改）| 面板内部预留几个 order。**改这里会直接写回预制体**，并重排本层 |
| **备注**（可点） | 这个界面是干什么的，写人话。空的时候显示 `＋ 点击备注`，点开在小窗里写 |
| `ID: 10000` | **跳转 ID**，导出策划表时当主键。从 10000 起只增不减，怎么挪都不变 |
| **路径**(淡蓝) | 可**鼠标划选 → Ctrl+C 复制** |
| `~估N` / `实N` | **预估批次 / 运行时实测批次**(红绿灯着色，悬停看构成) |
| `X.XM` | **纹理运行内存**(红绿灯) |
| `射线N` | **RaycastTarget 开启数**(红绿灯) |
| **测** | Play 模式下实测该界面真实批次 |
| 📁 / 🧊 / 🔍 | 系统文件夹定位 / 打开预制体编辑 / Project 选中 |

> 序号或厚度整段**标红** = 这一行越出了本层区间、或者和另一个界面抢号。悬停看原因，这类项不会生成常量。

> **备注**：`Ui_TEST_1` 这种名字过两个月自己都想不起来是什么，所以给每个界面留了一句话的位置。
> 有备注时直接显示在行里（淡绿色），不用点开——要点开才看得见的信息基本等于没有。
> 小窗在管理器正中间弹出，**点窗口外面就关、内容自动保存**，不会写半天点错地方就没了。
> 备注存在 `UIConfig.json`（UTF-8，中文不乱码），**不进预制体、不进包体、也不进生成的 `UIPath.cs`**——
> 它随时会改，写进常量文件只会让每改一句话就得重新生成一次。

> 📸 ![打开UI编辑器](Assets/Image/每行元素讲解.png)

---

### 六·五、序号与厚度（面板之间的上下关系）

每个面板根 Canvas 的 `sortingOrder`（列表里的**序号**）决定谁盖在谁上面，**全工程共用这一条数轴**。
层级只是把数轴切成互不重叠的段，所以「任意弹窗一定盖在任意主界面之上」是号段本身保证的，不需要运行时判断。

**序号是算出来的，不用也不能手填。** 规则只有一条：同一层按先后顺序，从该层区间起点开始挨个排，
每个面板占 `厚度 + 1` 个号。

| 你要做的事 | 怎么做 |
|---|---|
| 改同层里两个界面的上下关系 | 拖抓手，或点 ▲ / ▼ |
| 给面板内部留出 order（比如拖拽中的物品要盖住自己的格子，但不能盖到下一个面板）| 改**厚度** |
| 换一个层 | 改**层级**下拉，自动接到新层末尾，旧层让出的号自动收回 |

举例：某层三个界面，厚度分别是 0 / 2 / 0，排出来就是 `1100`、`1101–1103`、`1104`。
**序号不连号不是漏号**，是被上一个界面的厚度占住了。

任何一种改动（调序、改厚度、换层、新增、删除）之后，本层都会**整层重排**，所以列表里不会出现空洞或重叠。
层级标题右边的**整理**按钮日常用不到，它是给「数据被外部改乱」用的 —— 比如有人直接在预制体 Inspector 里改了厚度，
或者手工编辑过 `UIConfig.json`。（在预制体里改厚度后回到管理器窗口，也会自动回读并重排。）

> **厚度存在预制体上**（`UIPanelBehaviour.thickness`），预制体是权威来源；管理器里改厚度会写回预制体。
> 新挂 `UIPanelBehaviour` 的面板默认厚度为 **0**（只占自己一个号），界面内部真要分层时再按需调大。

---

### 六·六、跳转ID 表（左侧第二个页签）

一张只读的对照表：**第一列跳转ID，第二列脚本类名（预制体名 + `_Temp`）**，外加备注、层级和路径。
它不存任何东西，每帧直接读当前列表，所以切过来永远是最新的，没有「刷新」按钮。
新发现的界面会随 UI 列表一起更新。给策划导出前，请先确认层级并保存配置。

**这页想说明的事只有一件：开界面有两种写法，给策划配表一律用 ID。**

```csharp
OpenUI_Local<Ui_Main_Temp>();   // 按脚本类型：代码里写死开哪个界面时用
OpenUI_ById(10000);             // 按跳转ID：界面由数据决定时用
```

名字会随预制体改名而变，**ID 不会**——从 10000 起只增不减，怎么挪都不变。所以凡是"界面由表决定"的地方
（红点指向、公告跳转、新手引导、活动入口）都该配 ID。

| 按钮 | 做什么 |
|---|---|
| **复制到剪贴板** | 制表符分隔的两列，直接粘进 Excel / 飞书表格就自动分列 |
| **格式** 下拉 | CSV / TXT / JSON / Excel(.xlsx) 四选一，换格式会自动改路径后缀 |
| **导出到** | 可直接手填或粘贴完整路径；留空则导出时弹窗选 |
| **导出** | 按选中的格式写文件 |

> 路径和格式记在 **EditorPrefs**（本机、按工程区分），改完立刻生效，**不用点保存配置**，下次打开窗口还在。
> 故意不写进 `UIConfig.json`：那是台绝对路径，而 json 跟着仓库走，存进去等于把自己的桌面路径推给所有人。

| 格式 | 说明 |
|---|---|
| **CSV** | UTF-8 **带 BOM**，Excel / WPS 双击打开不乱码 |
| **TXT** | 制表符分隔，纯文本工具友好 |
| **JSON** | 数组，每项含 `jumpId / name / type / layer / layerName / path`，给自己的工具链读 |
| **Excel** | 真正的 `.xlsx`（内部是 zip + OOXML，手写生成，**不依赖任何第三方表格库**）。ID 列写成数字，表格里可直接排序筛选 |

ID、脚本类名、备注、路径都能**鼠标划选 Ctrl+C**；搜索框按 **ID / 界面名 / 备注**三者匹配——
知道是"背包"但想不起预制体叫什么，这是最常见的找法。

导出的五列是 `跳转ID, 界面名, 备注, 脚本类名, 所属层级`。**不预留表头行列、不迁就任何表格框架**——
策划用鲁班也好、自己写的表也好，只要最后能把那个 int 传进 `OpenUI_ById` 就行，代码只认这个数。

> ID 重复会**整行标红**，工具栏也会提示个数。这不是小问题：生成的 `UIInfoByJumpId` 是字典初始化器，
> 重复键会在静态构造时抛异常、让整个 `UIPathConstants` 不可用，所以「生成路径常量」会直接拦下不生成。
> 正常发号不会重复，手工改过 `UIConfig.json` 才会。

---

### 七、体检三指标（怎么看、怎么优化）
| 指标 | 含义 | 红绿灯 | 优化手段 |
|---|---|---|---|
| **批次(估/实)** | 合批后的 DrawCall | ≤8绿 / ≤16黄 / >16红 | 打图集、关多余 RaycastTarget、避免图集交错 |
| **内存 (XM)** | 依赖纹理运行内存(RAM,非打包体积) | <2M绿 / <6M黄 / ≥6M红 | 压缩格式(ASTC/ETC2)、降分辨率、关 Mipmap |
| **射线 (N)** | RaycastTarget 开启的图形数 | ≤8绿 / ≤20黄 / >20红 | 纯装饰/不点击的取消勾选 Raycast Target |

> 说明：**批次估/内存/射线** 都是**静态算、不用打包**；只有 `实N`(实测批次) 需要 Play 模式。

---

### 八、实测真实批次（Play 模式）
1. **进入 Play 模式(▶)**（建议在一个尽量空的场景里，数值最纯净）。
2. 点某行蓝色 **测** 按钮。
3. 工具临时生成该预制体、渲染几帧、读 `UnityStats.batches` 差值 → 写回 `实N`，并浮层提示。

> 注意：实测是"该界面单独、默认内容"的批次，是横向对比基准；真实上下文的批次可对着"▶ 当前帧总批次"手动读差值。

> 📸 ![打开UI编辑器](Assets/Image/实测真实批次.png)

---

### 九、生成路径常量
核对好层级后：
1. 点底部 **保存配置**(浮层提示已保存；有未保存改动时标题会显示 `UI管理器 *`)。
2. 点 **生成路径常量** → 生成 `Assets/NRFramework/UIPath.cs`(`UIPathConstants` 类)。
   - **会先做重名校验**：若有同名预制体(会导致常量类编译报错)，弹窗列出并中止，先改名再生成。
   - **先执行 1 再执行 2**。

> 📸 ![打开UI编辑器](Assets/Image/生成路径_1.png)


> 📸 ![打开UI编辑器](Assets/Image/生成路径_2.png)

## 🔑 生成的路径常量（UIPathConstants）

编辑器"生成路径常量"后，每个界面得到 5 个常量，直接喂给 `CreatePanelAsync`：

```csharp
// 生成物示例
public const string Pnl_Main_UIPanel   = "Assets/Project/Prefabs/Gui/Main/Pnl_Main.prefab";
public const int    Pnl_Main_UIlayer   = 4;      // MainLayer
public const int    Pnl_Main_Order     = 1100;   // 根 Canvas 的 sortingOrder
public const int    Pnl_Main_Thickness = 0;      // 面板内部预留的 order 个数
public const int    Pnl_Main_JumpId    = 10000;  // 跳转 ID（策划表主键）

// 用法：路径 + 层级 一起用，零手写字符串；异步回调拿实例
Game.Instance.uiRoots[UIPathConstants.Pnl_Main_UIlayer].uI
    .CreatePanelAsync<Pnl_Main_Temp>(UIPathConstants.Pnl_Main_UIPanel, (ok, panel) =>
    {
        if (!ok) return;
        // panel 已创建并绑好组件，这里做初始化
    });

// 想让管理器里配好的序号真正生效，用带 sortingOrder 的重载：
Game.Instance.uiRoots[UIPathConstants.Pnl_Main_UIlayer].uI
    .CreatePanelAsync<Pnl_Main_Temp>(nameof(Pnl_Main_Temp),
        UIPathConstants.Pnl_Main_UIPanel, UIPathConstants.Pnl_Main_Order, (ok, panel) => { });
```

> **越出本层区间、或者和别的界面抢号的界面不会生成常量**，生成时会在 Console 里逐条列出来。
> 不传 `_Order` 的话面板仍按「打开顺序依次叠放」走运行时自动发号，管理器里排的序号不生效。
还生成四份查询表：

| 表 | 键 | 值 | 用途 |
|---|---|---|---|
| `UIInfoDictionary` | 预制体名 | `UIInfo` | **推荐**。一次查到路径 / 层级 / 序号 / 厚度 / 跳转ID |
| `UIInfoByJumpId` | 跳转ID | `UIInfo` | 策划表配的跳转、红点指向、引导指向 |
| `UIPathDictionary` | 预制体名 | 路径 | 旧接口，保留兼容 |
| `UILayerDictionary` | 预制体名 | 层级枚举 | 旧接口，保留兼容 |

```csharp
public readonly struct UIInfo
{
    public readonly string name;       // 预制体名，也是 xxx_Temp 去掉后缀的部分
    public readonly string path;
    public readonly int layer;         // 层级下标，拿去索引 Game.Instance.uiRoots
    public readonly int order;         // 根 Canvas 的 sortingOrder
    public readonly int thickness;
    public readonly int jumpId;
}
```

---
---

### 十、常见问题
- **关窗口提示"有未保存改动"**：你改了层级/激活没点保存，选保存即可。
- **改了 `UILayerConfig` 后编辑器没变**：到 UI 管理器点 **🔄 刷新层级** 重新读配置。
- **编译报 `Graphic/Image/Canvas` 找不到**：给 `NRFramework.Editor.asmdef` 加 `UnityEngine.UI` 引用。
- **内存别相加**：共享图集会各行重复计，是运行内存参考、非打包体积。

## ⚠ 接入约定：GGame 启动预制体（Init 前必看）

框架启动时 `UIManager` 会 `Resources.Load<GameObject>("GGame")` 加载一个**启动预制体 `GGame`**，里面含 UI 根画布、UI 相机等；`Game.Instance.Init()` 依赖它。

**三个硬约束（这三个"名字"不能动，改了框架就找不到 UI 根、跑不起来）：**

| 名字 | 框架怎么用 | 约束 |
|---|---|---|
| `GGame` | `Resources.Load<GameObject>("GGame")` | 预制体必须叫 `GGame`，且放在**某个 `Resources/` 目录**下 |
| `UICanvas` | 从 GGame 实例的子树里按名找（不全局搜） | GGame 里的画布 GameObject 必须叫 `UICanvas`（GGame 内唯一即可） |
| `UICamera` | 从 GGame 实例的子树里按名找（不全局搜） | GGame 里的相机 GameObject 必须叫 `UICamera`（GGame 内唯一即可） |

**除这三个名字外，GGame 随便改** —— 往里拖加载/进度条界面、改布局、加子物体、别人扩展结构，都不影响框架。

**GGame 不随包**（归你项目维护），但框架给了**一键生成**。引入本包后你项目里得有一份 `Assets/Resources/GGame.prefab`，否则启动 `Resources.Load("GGame")` 找不到、UI 起不来。步骤：
1. **一键生成**：菜单 `NRFramework ▸ 生成 GGame`，自动把包内模板拷到你项目的 `Assets/Resources/GGame.prefab`。
2. **改成你要的**：往生成出来的 GGame 里拖加载 / 进度条界面、改布局、加子物体 —— 它是你自己的资源，随便改。
3. **守住三个名字**（见上表）：`GGame` / `UICanvas` / `UICamera` 不能改，其余随便。
4. 将来接入 **YooAsset** 后，可改由 YooAsset 按地址加载。

---

## 🔌 换资源加载器（接 YooAsset / Unity AssetBundle）

框架加载 panel/widget 预制体走 **`IUIResLoader` 接口（唯一入口，全异步）**。默认 `DefaultUIResLoader` 在编辑器用 `AssetDatabase` **同步加载 + 立即回调**（开箱即用，开发期无感）；**打包运行时必须换成你的加载器**，否则会打印错误、加载不到 UI。

接口只有两个方法：
```csharp
public interface IUIResLoader
{
    // 按 path 异步加载预制体，完成回调 onLoaded(prefab)；失败回调 null。
    // path 语义由实现决定：AssetDatabase=资产路径 / YooAsset=地址 / AssetBundle=bundle名/资源名。
    void LoadPrefabAsync(string path, Action<GameObject> onLoaded);

    // 面板 / widget 销毁时框架会自动调用。YooAsset、AssetBundle 必须在这里释放句柄；
    // Resources / AssetDatabase 版空实现即可。
    void ReleasePrefab(string path);
}
```

实现接口 + 启动前注入一行即可，**不用改框架源码**：
```csharp
UIRes.Loader = new YooUIResLoader();          // 或 new AssetBundleUIResLoader(this);
Game.Instance.Init();
```

写实现时有三条必须守住：

1. **`ReleasePrefab` 不能留空。** 框架在 `ClosePanel`（关闭动画播完后）和 `DestroyPanel` 时会自动调用它。YooAsset / AssetBundle 不释放，句柄和 bundle 会常驻到进程结束。
2. **同一个 path 可能被加载多次**（例如列表里 10 个 item 共用一个 widget prefab）。必须自己做引用计数：`Load` 时 +1，`Release` 时 -1，减到 0 才真正释放。直接 `Dictionary<path, handle>` 一 Release 就把别人还在用的资源抽走。
3. **加载失败时框架不会调 `ReleasePrefab`。** `LoadPrefabAsync` 回调了 `null` 之后，失败的那次 handle 必须在 loader 内部自己释放，否则路径配错一次就漏一个。

> `path` 就是你 `UIPathConstants` 里的路径/地址 —— 怎么解释由你的 loader 定。
> GGame 启动预制体是单独用 `Resources.Load("GGame")` 加载的（见「GGame 约定」），是启动地基、**不走这个 loader**。
> 下面两份示例复制到**你的游戏工程**里用，不要放进本框架包（包里不能引用 YooAsset）。API 按 YooAsset 2.x / Unity 2021.3 来写，版本有差异时对照官方文档改方法名即可。

### 示例 A：YooAsset

`path` = YooAsset 的定位地址（location），跟你 `UIPathConstants` 里填的一致。
```csharp
using System;
using System.Collections.Generic;
using UnityEngine;
using YooAsset;
using NRFramework;

public class YooUIResLoader : IUIResLoader
{
    private class Entry
    {
        public AssetHandle Handle;
        public int RefCount;                                  // 成功加载且尚未 Release 的次数
        public readonly List<Action<GameObject>> Waiters = new List<Action<GameObject>>();
    }

    private readonly Dictionary<string, Entry> _map = new Dictionary<string, Entry>();

    public void LoadPrefabAsync(string path, Action<GameObject> onLoaded)
    {
        if (_map.TryGetValue(path, out var exist))
        {
            // 已经在手里：加引用，立刻回调（多个 widget 共用同一 prefab 走这里）
            if (exist.Handle != null && exist.Handle.IsValid && exist.Handle.Status == EOperationStatus.Succeed)
            {
                exist.RefCount++;
                onLoaded?.Invoke(exist.Handle.AssetObject as GameObject);
                return;
            }
            // 第一次还在飞：排队，等它完成一起回调
            exist.Waiters.Add(onLoaded);
            return;
        }

        var handle = YooAssets.LoadAssetAsync<GameObject>(path);
        var entry = new Entry { Handle = handle };
        entry.Waiters.Add(onLoaded);
        _map[path] = entry;

        handle.Completed += h =>
        {
            if (!_map.TryGetValue(path, out var e) || e.Handle != h) return;

            if (h.Status != EOperationStatus.Succeed)
            {
                // 失败：框架不会再调 ReleasePrefab，必须自己把 handle 放掉
                Debug.LogError($"[YooUIResLoader] 加载失败 path={path} {h.LastError}");
                h.Release();
                _map.Remove(path);
                foreach (var cb in e.Waiters) cb?.Invoke(null);
                return;
            }

            e.RefCount = e.Waiters.Count;
            var prefab = h.AssetObject as GameObject;
            var cbs = e.Waiters;
            e.Waiters.Clear();
            foreach (var cb in cbs) cb?.Invoke(prefab);
        };
    }

    public void ReleasePrefab(string path)
    {
        if (!_map.TryGetValue(path, out var entry))
        {
            Debug.LogWarning($"[YooUIResLoader] ReleasePrefab 找不到 {path}（加载失败时已自释放，或重复释放）");
            return;
        }
        if (entry.Waiters.Count > 0) return;   // 还在加载中，等 Completed 再释放（框架正常不会走到这）

        entry.RefCount--;
        if (entry.RefCount > 0) return;

        if (entry.Handle != null && entry.Handle.IsValid)
            entry.Handle.Release();
        _map.Remove(path);
    }
}

// 启动入口：YooAsset 自身初始化完成之后、Game.Init 之前
UIRes.Loader = new YooUIResLoader();
Game.Instance.Init();
```

### 示例 B：Unity 自带 AssetBundle

`path` 约定为 `bundle名/资源名`，例如 `ui/Ui_TEST_1`。bundle 文件放在 `StreamingAssets/` 下，文件名 = bundle 名。接入时把 `UIPathConstants` 里的路径改成这个格式（或改下面的 `Parse` 适配你现有路径）。

> Android 上 `StreamingAssets` 在 apk 里压缩过，`LoadFromFile` 读不到，要换成 `UnityWebRequestAssetBundle`。下面示例以 PC / 编辑器的 `LoadFromFileAsync` 为主。
```csharp
using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using NRFramework;

public class AssetBundleUIResLoader : IUIResLoader
{
    private class BundleEntry
    {
        public AssetBundle Bundle;
        public int RefCount;
        public AssetBundleCreateRequest Request;
        public readonly List<Action<AssetBundle>> Waiters = new List<Action<AssetBundle>>();
    }

    private class AssetEntry
    {
        public GameObject Prefab;
        public int RefCount;
        public string BundleName;
        public readonly List<Action<GameObject>> Waiters = new List<Action<GameObject>>();
    }

    private readonly MonoBehaviour _runner;                   // 用来跑协程，挂到启动物体上把 this 传进来
    private readonly string _root;                            // bundle 所在目录
    private readonly Dictionary<string, BundleEntry> _bundles = new Dictionary<string, BundleEntry>();
    private readonly Dictionary<string, AssetEntry> _assets = new Dictionary<string, AssetEntry>();

    public AssetBundleUIResLoader(MonoBehaviour runner, string bundleRoot = null)
    {
        _runner = runner;
        _root = string.IsNullOrEmpty(bundleRoot) ? Application.streamingAssetsPath : bundleRoot;
    }

    public void LoadPrefabAsync(string path, Action<GameObject> onLoaded)
    {
        Parse(path, out string bundleName, out string assetName);

        if (_assets.TryGetValue(path, out var exist) && exist.Prefab != null)
        {
            exist.RefCount++;
            _bundles[exist.BundleName].RefCount++;
            onLoaded?.Invoke(exist.Prefab);
            return;
        }
        if (exist != null && exist.Waiters.Count > 0)
        {
            exist.Waiters.Add(onLoaded);
            return;
        }

        var asset = new AssetEntry { BundleName = bundleName };
        asset.Waiters.Add(onLoaded);
        _assets[path] = asset;

        LoadBundle(bundleName, bundle =>
        {
            if (bundle == null)
            {
                FinishAsset(path, null);
                return;
            }
            _runner.StartCoroutine(LoadAssetCo(path, bundle, assetName));
        });
    }

    public void ReleasePrefab(string path)
    {
        if (!_assets.TryGetValue(path, out var asset))
        {
            Debug.LogWarning($"[AssetBundleUIResLoader] ReleasePrefab 找不到 {path}");
            return;
        }
        if (asset.Waiters.Count > 0) return;

        asset.RefCount--;
        ReleaseBundle(asset.BundleName);
        if (asset.RefCount > 0) return;
        _assets.Remove(path);
    }

    private void LoadBundle(string bundleName, Action<AssetBundle> onLoaded)
    {
        if (_bundles.TryGetValue(bundleName, out var exist))
        {
            if (exist.Bundle != null)
            {
                exist.RefCount++;
                onLoaded?.Invoke(exist.Bundle);
                return;
            }
            exist.Waiters.Add(onLoaded);
            return;
        }

        var req = AssetBundle.LoadFromFileAsync($"{_root}/{bundleName}");
        var entry = new BundleEntry { Request = req };
        entry.Waiters.Add(onLoaded);
        _bundles[bundleName] = entry;
        _runner.StartCoroutine(LoadBundleCo(bundleName, req));
    }

    private IEnumerator LoadBundleCo(string bundleName, AssetBundleCreateRequest req)
    {
        yield return req;
        var entry = _bundles[bundleName];
        entry.Request = null;
        entry.Bundle = req.assetBundle;
        if (entry.Bundle == null)
        {
            Debug.LogError($"[AssetBundleUIResLoader] bundle 加载失败 {bundleName}");
            _bundles.Remove(bundleName);
            foreach (var cb in entry.Waiters) cb?.Invoke(null);
            yield break;
        }
        entry.RefCount = entry.Waiters.Count;
        var cbs = entry.Waiters;
        entry.Waiters.Clear();
        foreach (var cb in cbs) cb?.Invoke(entry.Bundle);
    }

    private IEnumerator LoadAssetCo(string path, AssetBundle bundle, string assetName)
    {
        var req = bundle.LoadAssetAsync<GameObject>(assetName);
        yield return req;
        FinishAsset(path, req.asset as GameObject);
    }

    private void FinishAsset(string path, GameObject prefab)
    {
        if (!_assets.TryGetValue(path, out var asset)) return;
        var cbs = asset.Waiters;
        asset.Waiters.Clear();

        if (prefab == null)
        {
            // 失败：框架不会调 ReleasePrefab，把刚才 LoadBundle 加上的那次引用退掉
            ReleaseBundle(asset.BundleName);
            _assets.Remove(path);
            foreach (var cb in cbs) cb?.Invoke(null);
            return;
        }

        asset.Prefab = prefab;
        asset.RefCount = cbs.Count;
        foreach (var cb in cbs) cb?.Invoke(prefab);
    }

    private void ReleaseBundle(string bundleName)
    {
        if (!_bundles.TryGetValue(bundleName, out var entry)) return;
        entry.RefCount--;
        if (entry.RefCount > 0) return;
        if (entry.Bundle != null) entry.Bundle.Unload(false);   // false：已实例化的界面不受影响
        _bundles.Remove(bundleName);
    }

    // path = "bundle名/资源名"。想沿用 Assets/Prefabs/xxx.prefab 这种路径，改这里做映射即可。
    private static void Parse(string path, out string bundleName, out string assetName)
    {
        int i = path.LastIndexOf('/');
        if (i < 0) { bundleName = path; assetName = path; return; }
        bundleName = path.Substring(0, i);
        assetName = path.Substring(i + 1);
    }
}

// 启动入口：把挂在启动物体上的 MonoBehaviour 传进去（用来跑协程）
UIRes.Loader = new AssetBundleUIResLoader(this);
Game.Instance.Init();
```

---

## 🚀 快速开始

> **接入前置（各做一次）**：菜单 `NRFramework` 下一键生成两份开箱资源 —— **生成 GGame**（启动预制体，含 UICanvas / UICamera，到 `Assets/Resources/`，见「GGame 约定」）+ **生成 UILayerConfig**（层级配置，默认 12 层，到 `Assets/NRFramework/Resources/`，见「层级体系」）。都是你自己的资源、可随便改。

### 1. 初始化框架（启动时调一次）
```csharp
using NRFramework;       // UIRes / IUIResLoader / Game（已统一到 NRFramework，一个 using 全搞定）

void Start()   // 游戏启动入口，这几步的顺序很重要
{
    // ① 用 YooAsset / Addressables 时：先确保它自己初始化完、资源包就绪
    //    （用 Resources / 编辑器 AssetDatabase 直接跳过这步）
    // await InitYooAsset();

    // ② 注入资源加载器（不写 = 默认编辑器 AssetDatabase，编辑器测试够用；
    //    打包必须设。YooAsset / Unity AssetBundle 的完整写法见上方「换资源加载器」）
    // UIRes.Loader = new YooUIResLoader();
    // UIRes.Loader = new AssetBundleUIResLoader(this);

    // ③ 初始化 UI 框架：出 GGame 地基（Resources.Load）+ 读 UILayerConfig 建各层 UIRoot
    Game.Instance.Init();

    // ④ 之后即可开面板（见「2. 打开一个面板」）
}
```
> **顺序要点**：`UIRes.Loader` 要在**第一次开面板之前**设好（放 `Init()` 前最省心）；用 YooAsset 还要**先确保 YooAsset 自身已初始化**。GGame 是启动地基，`Init` 里固定走 `Resources.Load`、不受 loader 影响。

### 2. 打开一个面板（异步回调）
```csharp
// 取对应层级的 UIRoot（层级值用生成的 UIPath 常量）
var root = Game.Instance.uiRoots[UIPathConstants.Pnl_Main_UIlayer].uI;

// 异步创建：泛型=面板逻辑类，参数=预制体路径 + 完成回调 (bool 成功, 面板实例)
root.CreatePanelAsync<Pnl_Main_Temp>(UIPathConstants.Pnl_Main_UIPanel, (ok, panel) =>
{
    if (!ok || panel == null) return;   // 加载失败（如没注入 loader）直接返回
    // panel 已创建、组件已绑好，这里做初始化
});
```
> 面板加载是**异步**的，实例只在回调里拿得到 —— 想拿到 `panel` 后立刻 `Init(...)` 的，把逻辑写进回调。
> 需要指定 panelId / sortingOrder 的，用重载：`CreatePanelAsync<T>(panelId, path, sortingOrder, (ok, panel) => {})`。

### 3. 关闭 / 显隐面板（同步）
```csharp
root.ClosePanel<Pnl_Main_Temp>();            // 关闭(隐藏并清理)
root.DestroyPanel<Pnl_Main_Temp>();          // 彻底销毁
root.SetPanelVisible<Pnl_Main_Temp>(false);  // 只隐藏不销毁
```

### 4. 封装一个好用的开面板方法（异步回调版）

有两种封装，**按场景选**，不冲突，可以都留着。

#### 方式 A：按类型开（代码里知道要开哪个界面）

编译期检查、不用反射，**日常首选**。

```csharp
// 结合本地 UI 编辑器生成的 UIPathConstants，按类型名自动取层级 + 路径 + 序号。
// 加载是异步的，所以封装也走回调：拿到 panel 后在回调里 Init。
public static void OpenUI_Local<T>(Action<T> onCreated = null) where T : UIPanel
{
    var csName = typeof(T).Name;
    string key = csName.Replace("_Temp", "");
    if (!UIPathConstants.UIInfoDictionary.TryGetValue(key, out var info))
    {
        Debug.LogError($"[UI] 没有 {key} 的记录，先到 UI 管理器扫描并生成路径常量");
        return;
    }

    var uiroot = Game.Instance.uiRoots[info.layer];
    // 传 info.order：不传的话会走运行时自动发号，管理器里排的序号不生效
    uiroot.uI.CreatePanelAsync<T>(csName, info.path, info.order, (ok, panel) =>
    {
        if (!ok || panel == null) return;
        panel.gameObject.transform.SetParent(uiroot.obj.transform);
        onCreated?.Invoke(panel);
    });
}

// 调用：
OpenUI_Local<Pnl_Main_Temp>(p => p.Init(/* ... */));
```

#### 方式 B：按跳转ID 开（界面由数据决定）

策划在表里配一个 ID 就能跳任意界面，适合**红点、公告跳转、新手引导指向、活动入口**这类场景。

代价是**要反射**：ID 只能查到数据，查不到 `Pnl_Main_Temp` 这个类型，而 `CreatePanelAsync<T>` 是泛型方法。
不过反射只用来把泛型参数 `T` 定出来，定完就转交给上面的 `OpenUI_Local<T>`，不用另写一套开面板逻辑。

```csharp
// 反射只做一件事：把 T 定出来。缓存 MethodInfo —— GetMethod 每次都要扫一遍成员表，
// 引导、红点这种地方会频繁调。
private static MethodInfo sOpenGeneric;

/// 按跳转ID 开面板。类名约定 = 预制体名 + "_Temp"。
/// 回调只能给到 UIPanel —— 编译期手上只有一个 int，拿不到具体类型。
public static void OpenUI_ById(int jumpId, Action<UIPanel> onOpened = null)
{
    if (!UIPathConstants.UIInfoByJumpId.TryGetValue(jumpId, out var info))
    {
        Debug.LogError($"[UI] 跳转ID {jumpId} 查不到界面，检查策划表或重新生成路径常量");
        onOpened?.Invoke(null);
        return;
    }

    // 面板逻辑类和调用方在同一个程序集时这样找得到；分了程序集要带程序集名，
    // 或者自己维护一张 名字 → Type 的表
    var type = Type.GetType(info.name + "_Temp");
    if (type == null || !typeof(UIPanel).IsAssignableFrom(type))
    {
        Debug.LogError($"[UI] 找不到类型 {info.name}_Temp（类名没按约定？IL2CPP 裁剪了？）");
        onOpened?.Invoke(null);
        return;
    }

    sOpenGeneric = sOpenGeneric ?? typeof(Main).GetMethod(nameof(OpenUIByIdImpl),
        BindingFlags.NonPublic | BindingFlags.Static);
    sOpenGeneric.MakeGenericMethod(type).Invoke(null, new object[] { onOpened });
}

// 桥接：把 Action<UIPanel> 包成 OpenUI_Local 要的 Action<T>
private static void OpenUIByIdImpl<T>(Action<UIPanel> onOpened) where T : UIPanel
{
    OpenUI_Local<T>(panel => onOpened?.Invoke(panel));
}

/// 按跳转ID 关面板。这边不用反射：ClosePanel 有收字符串 panelId 的非泛型重载，
/// 而 panelId 就是类名，等于预制体名 + "_Temp"。
public static void CloseUI_ById(int jumpId)
{
    if (!UIPathConstants.UIInfoByJumpId.TryGetValue(jumpId, out var info)) { return; }
    Game.Instance.uiRoots[info.layer].uI.ClosePanel(info.name + "_Temp");
}

// 调用：
OpenUI_ById(10000);
OpenUI_ById(10000, p => Debug.Log($"开好了 {p.panelId}"));
```

> 别去直接反射 `CreatePanelAsync<T>`。它的回调是 `Action<bool, T>`，带方法自己的泛型参数，
> `GetMethod(name, types)` 按参数类型匹配是找不到的，还得自己构造委托才能在回调里做事。
> 转交给 `OpenUI_Local<T>` 要省事得多。

> **IL2CPP 注意**：`Type.GetType` 找的类如果代码里没被直接引用过，可能被裁剪掉。
> 给这些面板类加 `[UnityEngine.Scripting.Preserve]`，或在 `link.xml` 里保住所在程序集。
> 想完全避开反射，就自己维护一张 `Dictionary<int, Action>`，每项显式调 `OpenUI_Local<具体类型>()` ——
> 多写几行，换来编译期检查和零裁剪风险。

> 两种方式产出的面板完全一样，区别只在"界面是代码写死的还是数据配的"。
> **只有 B 需要反射**，所以如果你的项目没有数据驱动跳转的需求，用 A 就够了。
> 这两套方法在示例工程的 `Assets/Main.cs` 里有完整可运行的版本。

**关闭 / 显隐 / 判断是否打开**——这三个操作的都是**已经加载进内存的面板**（查字典、`SetActive`、`Destroy`），
不涉及资源加载，所以**都是同步的，不需要回调**。取层级 / uiroot 的写法和 `OpenUI_Local` 完全一致：

```csharp
// 关闭面板
public static void CloseUI_Local<T>() where T : UIPanel
{
    var csName = typeof(T).Name;
    string result = csName.Replace("_Temp", "");
    int panelType = (int)UIPathConstants.UILayerDictionary[result];
    var uiroot = Game.Instance.uiRoots[panelType];
    uiroot.uI.ClosePanel<T>();
}

// 显 / 隐（不销毁，只切 active）
public static void SetPanelVisible_Local<T>(bool isActive) where T : UIPanel
{
    var csName = typeof(T).Name;
    string result = csName.Replace("_Temp", "");
    int panelType = (int)UIPathConstants.UILayerDictionary[result];
    var uiroot = Game.Instance.uiRoots[panelType];
    uiroot.uI.SetPanelVisible<T>(isActive);
}

// 是否已打开
public static bool IsPanelOpened<T>() where T : UIPanel
{
    var csName = typeof(T).Name;
    string result = csName.Replace("_Temp", "");
    int panelType = (int)UIPathConstants.UILayerDictionary[result];
    var uiroot = Game.Instance.uiRoots[panelType];
    return uiroot.uI.IsPanelOpened<T>();
}

// 调用：
CloseUI_Local<Pnl_Main_Temp>();
SetPanelVisible_Local<Pnl_Main_Temp>(false);
if (IsPanelOpened<Pnl_Main_Temp>()) { /* ... */ }
```
> **只有"开面板"要异步**（`CreatePanelAsync` 要等 prefab 加载）；关闭 / 显隐 / 判断都是同步的。
> （也可以走 Luban 配表拿层级 / 路径，思路一样，把 `CreatePanel` 换成 `CreatePanelAsync` 的回调写法即可。）

---

## 🖼️ 制作一个界面（完整流程）

### 第 1 步：做预制体 + 挂行为脚本
- 用 UGUI 拼好界面预制体。
- 根节点挂 **`UIPanelBehaviour`**（Widget 用 `UIWidgetBehaviour`）。

### 第 2 步：标记要绑定的节点
- 选中要在代码里用的节点（按钮/文本/图片…）→ 右键 **`SetAsUIOpElement`** 标记为操作元素。
- 取消标记用 `RemoveUIOpElement`。
- **你可以选中右键快捷全部set属性**
> 📸 ![打开UI编辑器](Assets/Image/界面制作_1.png)
---
### 第 3 步：生成 Base 代码
- 在 `UIPanelBehaviour` 的 Inspector 上点 **生成/导出 Base**，会生成 `Xxx_Base` 类，
  自动把标记的节点绑成 `m_XXX` 字段、并在 `OnBindCompsAndEvents` 里连好事件。
  - **展示**
  - **ExportBase---ExportTemp** 一键导出代码base  一件导出代码temp （会根据editorsetting 自动生成路径代码配置，可以不需要手动）
  - **FindBase---FindTemp** 查找代码
  - **UpdateBaseName---UpdateTempName** 如果你的预制体改名字了，那么需要更新脚本名字
  - 按钮上方的 **Exported Base / Exported Temp** 是导出记录（上次导出用的类名），UpdateName 据此定位要改哪个旧脚本。

> **Inspector 里的中文说明**：`UIPanelBehaviour` 的字段名和枚举值都是纯英文（和代码里的标识符一致，方便直接搜）。
> 要看中文解释点面板右上角的 **「?」** 小按钮，会展开全部字段的说明（含每个枚举值的含义），再点收起；
> 悬停在字段名上看 tooltip 也是同一句话。
> 📸 ![打开UI编辑器](Assets/Image/展示.png)
### 第 4 步：写面板逻辑类（继承 Base）
```csharp
public class Pnl_Main_Temp : Pnl_MainBase
{
    protected override void OnCreated()
    {
        // 初始化：m_ 字段已绑好，直接用
        m_Txt_Title_Text.text = "主界面";
    }

    protected override void OnClicked(Button button)
    {
        if (button == m_Btn_Start_Button) { /* 点了开始 */ }
    }

    protected override void OnDestroying() { /* 清理 */ }
}
```

### 第 5 步：打开它（异步回调）
```csharp
Game.Instance.uiRoots[UIPathConstants.Pnl_Main_UIlayer].uI
    .CreatePanelAsync<Pnl_Main_Temp>(UIPathConstants.Pnl_Main_UIPanel, (ok, panel) =>
    {
        if (ok) { /* panel 就绪 */ }
    });
```



## 🧱 Widget 用法

Widget 是"界面里的可复用子模块"（如一个道具格子、一条列表项）。**Widget 基本都是界面预制体里已经摆好的子物体，走同步，不碰资源加载**。三个接口，名字就是它干的事：

| 接口 | 干什么 | 同步/异步 |
|---|---|---|
| `BindWidget<T>(behaviour)` | 把界面里**已有**的节点包成 Widget，不生成任何物体 | 同步，直接返回 T |
| `CloneWidget<T>(parent, templateBehaviour)` | `Instantiate` 一份模板挂到父节点下（列表项） | 同步，直接返回 T |
| `LoadWidgetAsync<T>(parent, path, cb)` | 按路径加载一个**独立的** Widget 预制体 | 异步，回调拿 T |

### 一、常用：同步
```csharp
// A. 把界面里已有的一个节点包成 Widget（不复制）
var header = BindWidget<Wdg_Header_Temp>(m_Header_UIWidgetBehaviour);

// B. 从一个现成模板克隆 N 份（排行榜 / 背包格子这类列表）
for (int i = 0; i < dataList.Count; i++)
{
    // widgetId 要各不相同，否则后一个会被拒绝并报错
    var item = CloneWidget<Preb_Item_Temp>("Item_" + i, contentTrans, m_Preb_Item_UIWidgetBehaviour);
    item.Setup(dataList[i]);
}
```
模板对象记得在预制体里设成隐藏，`CloneWidget` 会把克隆体 `SetActive(true)`。

### 二、少用：从独立预制体加载
只有当这个 Widget **不在界面预制体里**、需要单独从磁盘 / YooAsset 取时才用：
```csharp
LoadWidgetAsync<Wdg_Popup_Temp>(parentTransform, "Assets/.../Wdg_Popup.prefab", (ok, w) =>
{
    if (ok) { w.Setup(/* ... */); }
});
```

> **1.4.0 改名**：`CreateWidget` → `BindWidget`，`CreateWidgetAsync` → `LoadWidgetAsync`，`CloneWidgetAsync` 删除。
> 原因是旧名字对不上实现——`CreateWidget` 一个物体都不创建，而 `CloneWidgetAsync` 的函数体和 `CreateWidgetAsync` 逐行相同、根本没有克隆行为。
> `CloneWidget` 保持不变。升级后按上面的对应关系改调用处即可，编译器会把所有需要改的地方报出来。

### 销毁 Widget
```csharp
DestroyWidget("Item_3");        // 按 id
DestroyWidget<Wdg_Header_Temp>();
DestroyAllWidgets();            // 全清（面板销毁时自动调）
```


## 🔗 事件绑定
Base 类已自动 `BindEvent`，逻辑类里重写对应回调即可：
```csharp
protected override void OnClicked(Button button) { }
protected override void OnValueChanged(Toggle t, bool v) { }
protected override void OnValueChanged(Slider s, float v) { }
```
也可订阅全局事件：`UIView.onButtonClickedGlobalEvent += ...`。

---

## ♻️ 生命周期（Panel/Widget 通用）
```
Create → OnBindCompsAndEvents(自动绑) → OnCreating → OnCreated → OnStart → OnEnable
关闭：OnDestroying → OnUnbindCompsAndEvents → OnDestroyed（子 Widget 自动递归销毁）
```
- 初始化写 `OnCreated`；清理写 `OnDestroying`。
- 需要每帧：`OnAddUpdate(cb)` / `OnRemoveUpdate(cb)`。（有些特定需求确实需要 update，不会写进自动生成模板里，需要时手动调用：什么时候需要启动 update、什么时候需要关闭 update。90% 功能不需要，同时也提供了切出游戏 / 回到游戏的处理。）

---

## 🔁 从旧同步版升级（迁移指南）

1.0.11 起面板 / Widget 加载**全异步**，创建接口从"返回实例"改成"回调拿实例"。老工程按下表迁移使用方代码（框架源码不用动）：

| 旧（同步） | 新（异步回调） |
|---|---|
| `var p = root.CreatePanel<T>(path); p.Init();` | `root.CreatePanelAsync<T>(path, (ok, p) => { if (ok) p.Init(); });` |
| 加载 Widget：`CreateWidget<T>(parent, path)` | `LoadWidgetAsync<T>(parent, path, (ok, w) => {})` |
| loader：`GameObject LoadPrefab(string path)` | `void LoadPrefabAsync(string path, Action<GameObject> onLoaded)` |
| 层级写死在 `Game.cs` | 改一份 `UILayerConfig`(SO)，`Init` 自动读 |

1.4.0 起 Widget 接口再改一次名（见上面「Widget 用法」）：`CreateWidget(behaviour)` → `BindWidget(behaviour)`，`CloneWidgetAsync` 删除。

**不用改**：`CloneWidget(templateBehaviour)`（同步克隆模板）；`ClosePanel` / `DestroyPanel` / `SetPanelVisible` / `GetPanel` 等也不变。

> 命名空间已统一到 `NRFramework`（`Game` / `UIRes` / `IUIResLoader` 一个 using 全含），旧代码若从 `NRFramework.UI` 引用 `Game` 报 CS0234，改成 `using NRFramework;` 即可。

---

## 📚 常用 API 速查

**UIRoot（管面板）**
| API | 说明 |
|---|---|
| `CreatePanelAsync<T>(path, (ok,panel)=>{})` | **异步**打开面板，回调拿实例 |
| `CreatePanelAsync<T>(panelId, path, sortingOrder, cb)` | 带 id / 指定 sortingOrder 的重载 |
| `ClosePanel<T>()` / `ClosePanel(id)` | 关闭 |
| `DestroyPanel<T>()` / `DestroyPanel(id)` | 销毁 |
| `SetPanelVisible<T>(bool)` | 显隐 |
| `GetPanel<T>()` / `GetPanel(id)` | 取面板实例 |
| `IsPanelOpened<T>()` / `ExistPanel<T>()` | 是否已开 |

**UIView（Panel/Widget 基类，管组件）**
| API | 说明 |
|---|---|
| `BindWidget<T>(behaviour)` | **同步**包裹界面里已有的节点 |
| `CloneWidget<T>(id, parent, templateBehaviour)` | **同步**克隆一份模板 |
| `LoadWidgetAsync<T>(parent, path, cb)` | **异步**加载独立的 Widget 预制体 |
| `DestroyWidget(id)` / `DestroyAllWidgets()` | 销毁（id 不存在只警告，不抛异常） |
| `GetWidget<T>()` / `ExistWidget(id)` | 取/判断（取不到返回 null） |

---

## ❓ FAQ
- **为什么开面板变成回调了？** 1.0.11 起加载全异步（对接 YooAsset 的必然形态）。面板实例只在 `CreatePanelAsync` 的回调里拿得到，把初始化写进回调即可。
- **打包后 UI 打不开、报"未注入 UI 资源加载器"？** 默认加载器只在编辑器可用；打包前必须 `UIRes.Loader = new YourLoader();`（在 `Game.Init()` 之前）。
- **改了 `UILayerConfig` 编辑器/运行没生效？** 编辑器到 UI 管理器点 **🔄 刷新层级**；运行时确认 `UILayerConfig.asset` 在某个 `Resources/` 下且 `Init()` 读到了。
- **编译报 `Graphic/Image/Canvas` 找不到？** 给 `NRFramework.Editor.asmdef` 加 `UnityEngine.UI` 引用。
- **内存那列能相加吗？** 不能——共享图集会重复计；它是**运行内存**参考，非打包体积。
- **图集降的是啥？** 主要降**批次(DrawCall)**，不降运行内存；降内存靠压缩格式/分辨率/关 Mipmap。
