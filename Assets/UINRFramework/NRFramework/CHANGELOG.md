# 更新日志

本文件记录每个版本的变化。版本号规则遵循 [语义化版本](https://semver.org/lang/zh-CN/)。

## [1.6.0] - 2026-12-18

### UI 管理器自动发现新增面板

- 打开 UI 编辑器或在项目资源变化后切回窗口，自动检查扫描目录。发现新面板时显示数量，并将它们加入「待确认层级」。没有新增时不弹窗。
- 自动检查按 GUID 跳过已登记的面板，只对新识别的面板做静态体检。重复点打开菜单会保留当前未保存的编辑。
- 点击「保存配置」写入新增项。原「扫描」按钮改名为「完整扫描」，用于同步改名、移动和删除，刷新所有面板的体检数据并保存。

### 升级说明

运行时接口和预制体结构保持不变。UI 管理器沿用旧版对已保存界面的确认规则，读取 v3 配置时保留原有序号和跳转 ID。保存后 `UIConfig.json` 的格式版本为 v4，未确认的界面下次打开仍在待确认区。团队共用配置时建议一起升级，旧版编辑器会把已保存的界面视为已确认。

## [1.5.0] - 2026-12-16

### 变更

框架的生成物不再散落在使用方的 `Assets/Resources/` 里，统一挂到 `EditorSetting.asset` 所在目录（默认 `Assets/NRFramework/`）：

| 文件 | 旧位置 | 新位置 |
|---|---|---|
| `UIConfig.json` | `Assets/Resources/` | `Assets/NRFramework/` |
| `path_config.json` | `Assets/Resources/` | `Assets/NRFramework/` |
| `UIPath.cs` | `Assets/Resources/` | `Assets/NRFramework/` |
| `UILayerConfig.asset` | `Assets/Resources/` | `Assets/NRFramework/Resources/` |
| `GGame.prefab` | `Assets/Resources/` | **不变** |

前三份是纯编辑器数据（`File.ReadAllText` 直读，不经 `Resources.Load`），放在 `Resources` 下只会被原样打进包体，`UIPath.cs` 还是个脚本。`UILayerConfig` 确实要被运行时 `Resources.Load` 读，所以它不能离开 `Resources`，只是挪进框架自己的 `Resources` 子目录 —— Unity 下所有 `Resources` 目录是合并的，`Resources.Load("UILayerConfig")` 照常读到，**运行时代码一行没动**。

- 路径改为跟着 `EditorSetting.asset` 的**实际位置**推算（`EditorSetting.RootDir` / `ResourcesDir`），不再写死。整个 `NRFramework` 目录挪到别处也不会失联。
- **老工程自动迁移**：打开一次 UI 编辑器就把老位置的四份文件搬过来，用 `AssetDatabase.MoveAsset` 保住 GUID 和 .meta，配置不丢。也可手动点菜单 `NRFramework ▸ 整理框架文件`。两边同名文件都存在时不自动搬，只打警告让人确认留哪份。

### 菜单重排

所有入口收到**顶层 `NRFramework` 菜单**下，按使用顺序排成一列：

| | 菜单项 | 原位置 |
|---|---|---|
| 1 | `生成 EditorSetting` | `NRFramework ▸ EditorSetting` |
| 2 | `生成 UILayerConfig` | `Tools ▸ NRFramework ▸ 创建 UILayerConfig（默认 12 层，到 Assets ▸ Resources)` |
| 3 | `生成 GGame` | `Tools ▸ NRFramework ▸ 创建 GGame（拷到 Assets ▸ Resources)` |
| 4 | `打开 UI 编辑器` | `Tools ▸ UI管理器` |
| 5 | `整理框架文件` | `Tools ▸ NRFramework ▸ 整理框架文件（搬到 EditorSetting 同目录)` |

**顺带修掉一个一直没人注意的坑**：菜单名里写了 `Assets/Resources`，而 Unity 把 `MenuItem` 路径里的 `/` 当子菜单分隔符，于是 `创建 GGame（拷到 Assets/Resources）` 被拆成了 `创建 GGame（拷到 Assets` ▸ `Resources)` 两级 —— 点一个命令要往右翻两层菜单。落点改到弹窗里说明，菜单名里不再出现路径。

- `生成 EditorSetting` 现在会 Ping 并选中资产（`Instance` 本就是「没有就建一份」），顺便去掉了每次点击都打一行 `Application.dataPath` 的遗留调试日志。

### UIPanelBehaviour Inspector

- **字段名和枚举值改回纯英文**，和 C# 标识符一模一样 —— 对着 Inspector 就能直接去代码里搜。原先是 `UIPanelType 面板类型`、`DontRespond 参与检测但不响应(吃掉返回键)` 这种中英混排，十来行排下来又长又乱，值还经常被面板宽度截断。
- 中文解释收进顶部标题行右侧的 **「?」按钮**，点开展示全部字段的中文说明（含每个枚举值的含义），再点收起。展开状态记在 `EditorPrefs` 里，不用每次重新点开。鼠标悬停字段名看 tooltip 也能拿到同一句话。
- `Animator 状态` 这一行同样改为英文（`Ready (AutoPlay available)` / `None (needs enabled Animator + Controller)`）。

### 导出 / 改名

- `Exported Base` / `Exported Temp` 两行记录的标签改为英文，与其它字段一致。
- **`UpdateBaseName` / `UpdateTempName` 改完名必定编译报错**：原先只改被改名的那个文件，继承它的 `Xxx_Temp`（`: XxxBase`）和业务里写死的 `OpenUI_Local<Xxx_Temp>()` 全部变成「找不到类型」，得自己满工程去找着改。现在改名会把 `Assets` 下所有 `.cs` 里的旧类名整词替换成新名，一次改干净。
- **`AssetDatabase.AssetPathToGUID(path)` 不能用来判断文件存不存在**：它从 2020.2 起默认带 `IncludeRecentlyDeletedAssets`，刚删掉的资源照样返回 GUID。三处误判一并改成看磁盘 ——
  - 改名时误报「目标名已存在，请先处理冲突」，而 Project 窗口里根本没有那个文件；
  - 删掉 Temp 脚本后重新 `ExportTemp`，仍然弹「已存在，覆盖后手写代码将丢失」；
  - 删掉 `GGame.prefab` 后点「生成 GGame」，提示「已经有了，不重复创建」，重建不了。
- `FindBase` 找不到文件时提示的是「请先 ExportTemp」，改成 `ExportBase`。

### 修复

- `EditorSetting.Instance` 只认死路径 `Assets/NRFramework/EditorSetting.asset`，使用方把目录挪走后会当成「没有配置」再建一份新的，原来配好的代码导出路径、预制体路径全部失效。现在找不到就全工程搜一份。
- 「创建 UILayerConfig」只检查目标路径存不存在，老工程那份在 `Assets/Resources/` 下时会再建一份。**两份 `UILayerConfig` 并存时，运行时 `Resources.Load` 和编辑器侧的 `FindAssets` 各挑各的**，表现为「Inspector 里改了层级，运行起来没生效」，排查起来毫无头绪。现在改为全工程查重并定位到已有的那份。

## [1.4.0] - 2026-12-12

### 变更（不兼容，需要改调用处）

Widget 的三个接口改名，名字对不上实现是看源码时最容易被带偏的地方：

| 旧 | 新 | 为什么 |
|---|---|---|
| `CreateWidget<T>(behaviour)` | `BindWidget<T>(behaviour)` | 它一个 GameObject 都不创建，只是把界面里已有的子物体包一层 |
| `CreateWidgetAsync<T>(…, path, cb)` | `LoadWidgetAsync<T>(…, path, cb)` | 它干的是按路径加载预制体，是三条里唯一真正走 `UIRes.Loader` 的 |
| `CloneWidgetAsync<T>(…, path, cb)` | **已删除** | 函数体和 `CreateWidgetAsync` 逐行相同，没有任何克隆行为，是复制粘贴留下的重复品 |

`CloneWidget`（同步 Instantiate 一份模板，排行榜 item 这类列表走它）名副其实，保持不变。升级后编译器会把所有要改的调用处报出来，照上表改即可。

### 修复

- `GetWidget` / `DestroyWidget` 在 Release 包里会崩。原来靠 `Debug.Assert` 挡 id 不存在，而 Assert 在打包时被整个剥离，紧接着 `widgetDict[widgetId]` 抛 `KeyNotFoundException`（一个 widget 都还没建时 `widgetDict` 为 null，则是 `NullReferenceException`）。**编辑器里一切正常，真机才炸**。现在取不到就打警告、返回 null / 忽略销毁，和已经处理过的 `GetPanel` / `SetPanelVisible` 保持一致。
- `BindWidget` / `CloneWidget` / `LoadWidgetAsync` 创建前校验 widgetId：重复或为空时报出界面名和 id 并放弃本次创建。以前撞 id 是从 `Dictionary.Add` 抛 `An item with the same key has already been added`，看不出是哪个界面、哪个 id。
- `CloneWidget` 克隆体上缺 `UIWidgetBehaviour` 时报错并销毁克隆体返回 null（原先同样只有 `Debug.Assert`，Release 下会继续往下走并空引用）。
- `Game.Init()` 重复调用不再抛异常。`Game` 是跨场景单例，启动脚本挂在场景里就会在切场景后再进一次，原先 `uiRoots.Add` 直接抛 `ArgumentException`，还会把层级 GameObject 再铺一整套。现在打警告并忽略。
- `UIManager.CreateRoot` 的三句 `Debug.Assert` 换成实际判断：rootId 重复时返回已有的 root（而不是新建一个顶掉旧的，否则挂在旧 root 上的面板会凭空失联），层级区间非法时报错返回 null。`Game.Init` 跳过返回 null 的层，避免真正的报错被一堆空引用淹掉。

## [1.3.0] - 2026-12-12

### 新增

- **界面备注**。每行多出一列，写清楚这个界面是干什么的（`Ui_TEST_1` 这种名字过两个月自己都想不起来）。
  - 有备注时**直接显示在行里**，不是只给个按钮 —— 要点开才看得见的信息基本等于没有；空的时候显示 `＋ 点击备注`。
  - 编辑小窗固定在管理器正中间弹出（贴着行弹的话，靠底部的行会把小窗挤出屏幕）。支持换行、超长可滚动。**点「保存」和点窗口外面走同一条写回逻辑**，不会写半天点错地方就没了。
  - 存在 `UIConfig.json`（显式 UTF-8 不带 BOM，中文不乱码；不带 BOM 是因为 JSON 规范不允许，带了别的语言的解析器会报错）。**不进预制体、不进包体、也不进生成的 `UIPath.cs`** —— 它随时会改，写进常量文件等于每改一句话就要重新生成一次。
- **跳转ID 表页**（左侧第二个页签，替换原先占位的「导出策划表」）。跳转ID ↔ 脚本类名 的只读对照表，每帧直读当前数据，切过去永远是最新的，没有刷新按钮。
  - ID、脚本类名、备注、路径都能鼠标划选 Ctrl+C；搜索按 ID / 界面名 / 备注三者匹配。
  - 重复ID 整行标红并在工具栏报个数 —— 生成路径常量时也会拦下，因为 `UIInfoByJumpId` 是字典初始化器，重复键会在静态构造时抛异常。
- **导出**：格式下拉框，CSV / TXT / JSON / **Excel(.xlsx)** 四选一，五列 `跳转ID, 界面名, 备注, 脚本类名, 所属层级`。另有「复制到剪贴板」，制表符分隔，直接粘进表格软件就分列。
  - Excel 导的是**真正的 `.xlsx`**（zip + OOXML 手写生成），**不依赖任何第三方表格库**；ID 列写成数字，表格里能直接排序筛选（写成文本的话按 ID 排序会得到 10000, 10001, 1002 这种字典序）。
  - CSV 是 UTF-8 **带 BOM**，Excel / WPS 双击打开不乱码。
  - 导出路径可直接手填或粘贴，也可点「浏览…」选；换格式自动改后缀。路径和格式记在 **EditorPrefs**（本机、按工程区分），改完立刻生效不用点保存配置 —— 故意不写进 `UIConfig.json`，那是台绝对路径，跟着仓库走只会制造冲突。

### 变更

- 跳转ID 在 UI 页和跳转ID 表里统一显示为**黄色**，和旁边的路径、统计数字区分开。
- 左侧页签栏放大（100×40 → 124×50）。

## [1.2.0] - 2026-12-10

### 新增

- 生成 `UIInfo` 结构体和两份查询表：`UIInfoDictionary`（按预制体名查）、`UIInfoByJumpId`（按跳转ID 查）。值里一次带齐路径 / 层级 / 序号 / 厚度 / 跳转ID，开面板不用再查两次字典，也终于拿得到序号。
  - 按类型开面板（代码里写死要开哪个界面）用 `UIInfoDictionary`，编译期检查、无反射。
  - 按跳转ID 开面板（界面由策划表决定，如红点 / 公告 / 引导指向）用 `UIInfoByJumpId`。ID 只能查到数据查不到类型，而 `CreatePanelAsync<T>` 是泛型方法，所以这条路需要反射拿 `Type` —— README「封装一个好用的开面板方法」一节给了两种完整写法和 IL2CPP 裁剪的注意事项。
- 生成前新增**跳转ID 重复校验**。`UIInfoByJumpId` 是字典初始化器，重复键会在静态构造时抛 `ArgumentException`，让整个 `UIPathConstants` 不可用且报错指不到源头。改为生成前拦下并列出冲突的预制体。正常发号不会重复，手工改过 `UIConfig.json` 才会。

### 变更

- `UIPathDictionary` / `UILayerDictionary` 保留不动，老代码不受影响；新代码建议改用 `UIInfoDictionary`。
- README 的 `OpenUI_Local<T>` 示例改为传 `info.order`。**原来的写法没传 sortingOrder**，走的是运行时自动发号，UI 管理器里排好的序号到不了 Canvas 上。
- 示例工程 `Assets/Main.cs` 补齐四个可直接运行的封装：`OpenUI_Local<T>` / `CloseUI_Local<T>`（按类型）、`OpenUI_ById` / `CloseUI_ById`（按跳转ID）。按 ID 开那条路的反射只用来定泛型参数 `T`，定完就转交给 `OpenUI_Local<T>`；按 ID 关则完全不用反射（`ClosePanel` 有收字符串 `panelId` 的重载）。

## [1.1.0] - 2026-12-10

本版主题：**面板叠放顺序（sortingOrder）从「运行时碰运气」变成「编辑期可配、可视」**。

### 新增

- UI 管理器新增**序号 / 厚度 / 跳转ID** 三列。序号就是面板根 Canvas 的 `sortingOrder`，一眼能看出同层里谁盖谁。
- **序号全自动推导，不用手填**：同层按先后顺序从层区间起点挨个排，每个面板占 `厚度 + 1` 个号。调序、改厚度、换层、增删之后整层自动重排，不会留空洞或重叠。
- **同层拖动排序**：行首抓手按住拖，松开在另一行上＝插到它前面。跨层拖动会被拒绝（换层请用层级下拉）。
- **▲ / ▼ 上移下移**：挪一格不用瞄准落点。
- **厚度双向同步**：在管理器里改厚度会写回预制体的 `UIPanelBehaviour`；在预制体 Inspector 里改完回到管理器，会自动回读并重排。
- **跳转ID**：从 10000 起只增不减，拖动 / 改序号 / 改厚度 / 换层都不会变，删界面也不回收。给导出策划表当主键用。
- **越界与抢号标红**：序号超出本层区间、或和另一个界面的占号区间相交时整段标红，悬停看原因；这类项不生成常量。
- 层级标题新增**区间显示**和**整理**按钮。整理 = 从预制体回读厚度 + 本层重排，用于修复外部改动造成的错乱。
- 生成的 `UIPathConstants` 每个界面多出三个常量：`_Order` / `_Thickness` / `_JumpId`。
- 窗口改为左右分栏，左侧页签：**UI** / **导出策划表**（后者开发中）。

### 变更

- `Config.kDefaultPanelThickness` 由 `5` 改为 `0`。含义是「本面板之上预留多少个 order 给界面内部使用」，默认预留会白白吃掉层级号段。**只影响新挂 `UIPanelBehaviour` 的预制体**，已有预制体存过的值不变。
- `UILayerConfig` 默认层级区间加宽：三个世界层各 200 个号，其余各 500（原为 50 / 100）。`sortingOrder` 是 int，号段留宽没有任何运行时代价。**只影响没有 `UILayerConfig.asset` 的工程**，已有配置文件不动。
- `UIPanelBehaviour` 的 Thickness 在 Inspector 里夹下限 0。负厚度会让排序里的「占 厚度+1 个号」变成占 0 个，悄悄串层且不报错。
- 扫描改为只认**根节点**上的 `UIPanelBehaviour`。挂在子节点上的会单独警告 —— 框架本来就只读根节点那一个，扫到子节点只会让列表和运行时对不上。
- `UIConfig.json` 格式版本升到 3，旧文件加载时自动迁移（按层重排序号、补发跳转ID），迁移后记得点保存。

### 移除

- 「操作」菜单里的**自动排序**。它写的是早已废弃的 `sortOrder` 字段，和真正生效的 `sortingOrder` 无关，点了只会让人误以为排序已生效。

## [1.0.13] - 2026-10-28

### 修复

- `UIRoot.ClosePanel` / `DestroyPanel`：关闭后只把状态写成 `Hidden` 而没有移除 key，导致面板关掉再开会被当成重复打开、界面出不来。改为直接移除占位。
- `UIPanel.PlayCloseAnim`：判断的是 `openAnimPlayMode`、调用的也是 `PlayOpenAnim`，有关闭动画的弹窗关闭时会再播一遍打开动画。
- `UIRoot.SetPanelVisible`：原来只有 `Debug.Assert` 保护，该断言在 Release 包里会被剥离，之后 `panelDict[panelId]` 直接抛 `KeyNotFoundException`。改为 `TryGetValue` + 警告日志。
- `UIRoot.GetPanel`：面板未打开时抛 `KeyNotFoundException`，改为返回 `null`。
- `UIRoot.FindPanelComponent`：缺少面板存在性判断，面板已关闭时抛 `KeyNotFoundException`。
- `UIRoot.CreatePanelAsync`：加载中被关闭后立刻重新打开时，先返回的那次加载会抢占 `panelDict`，而真正发起第二次打开的调用方反而收到失败回调。增加加载流水号核验身份。
- `UIRoot.CreatePanelAsync`：层级溢出原来只有 `Debug.Assert`，Release 下静默失效，面板会串到相邻层级。改为 `LogError` 并提示该调整哪里。
- `UIManager.SetBackgroundAndFocus`：焦点收集在命中独占面板（`GetFocusType.Get`）后没有停止，其下方面板会被错误地继续加入焦点列表。
- `UIManager.Awake`：启动校验失败后直接 return，三个集合保持 `null`，后续每次 `CreateRoot` 都抛空引用、把真正的错误信息刷没。初始化已提前。
- `UIManager.Awake`：增加 `UICanvas` / `UICamera` 上组件缺失的校验。
- `UIManager.GetFocusingPanels`：`UIPanel` 是普通 C# 对象，销毁后引用依然非 `null`，会把已销毁的面板返回给调用方。
- `UIBlocker`：面板销毁时无条件 `Unbind()`，而带关闭动画的面板是在背景重新绑定之后才真正销毁的，会把遮罩从别的面板身上扯走、导致背景凭空消失。新增 `UnbindFrom(parent)`，只解绑挂在自己身上的。
- `UIPanel.Close`：关闭动画播放期间面板仍可点击，连点会触发本不该发生的业务逻辑。关闭期间禁用射线。
- `UIPanel.PlayCloseAnim`：增加重入保护，避免 `onFinish` 二次触发导致重复销毁。
- `UIPanelBehaviour.ExistValidAnimator`：只判断组件存在且启用，挂了 Animator 却没配 Controller 时会空引用崩溃。增加 Controller 判空。
- `UIPanelBehaviour.DoAfterSeconds`：用的是 `WaitForSeconds`，`Time.timeScale = 0` 时计时停住，正在播关闭动画的面板永远走不到销毁、卡死在屏幕上。改用 `WaitForSecondsRealtime`。
- `UIView.CreateAsync`：预制体根节点缺少 `UIViewBehaviour` 时只有 `Debug.Assert`，Release 下紧接着空引用。改为明确报错并释放已加载的资源。

### 新增

- `DelayUIResLoader`：延迟若干帧回调的开发期假异步加载器。编辑器默认加载器是同步立即回调，框架中的异步分支（`Loading` 占位、加载中取消、加载流水号）在它下面不会被执行；接入真实加载器前建议先用它验证时序。

### 变更

- Inspector 标签全面中文化，枚举成员加 `[InspectorName]`（只影响显示，不影响序列化）。
- 修正枚举拼写：`DontRespone` → `DontRespond`，`DestorySelf` → `DestroySelf`。枚举按 int 存盘，已有 prefab 配置不受影响。
- `Config.kDefaultPanelThickness` 由 `10` 改为 `5`。
- `CreatePanelAsync` 的重复打开警告按真实状态区分，面板处于隐藏态时会提示改用 `SetPanelVisible(true)`。

## [1.0.12] 及更早

见 git 提交历史。
