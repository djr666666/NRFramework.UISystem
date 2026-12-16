using UnityEditor;
using UnityEngine;

namespace NRFramework
{
    /// <summary>
    /// 一键把包内的 GGame 模板拷到使用方项目的 Assets/Resources/GGame.prefab。
    /// GGame 是 UI 框架的启动预制体（含 UICanvas / UICamera），框架用 Resources.Load("GGame") 加载。
    /// 拷出来后就是使用方自己的资源，可随便改（拖加载界面 / 改结构 / 加子物体），
    /// 但别改 GGame / UICanvas / UICamera 三个名字（框架靠它们启动，见 Config.cs / README「GGame 约定」）。
    /// </summary>
    public static class GGameCreator
    {
        // 包内模板 NRFramework/Templates/GGame.prefab 的 GUID（与该 .meta 里的 guid 保持一致）
        private const string kTemplateGuid = "b2c4e6a8d0f2b4c6e8a0d2f4b6c8e0a2";
        private const string kTargetPath = "Assets/Resources/GGame.prefab";

        // 菜单名里不能带 "/"（Unity 当子菜单分隔符用）。原来写成"创建 GGame（拷到 Assets/Resources）"，
        // 被拆成了 "创建 GGame（拷到 Assets" ▸ "Resources)" 两级，点一个命令要往右翻两层。
        // 落点写在下面的弹窗里说就够了，不必挤进菜单名。
        [MenuItem("NRFramework/生成 GGame", false, 3)]
        public static void CreateGGame()
        {
            // 已存在就不覆盖，避免冲掉使用方改过的 GGame。
            // 不用 AssetPathToGUID 判断存在：它默认带 IncludeRecentlyDeletedAssets，刚删掉的照样返回 GUID
            if (AssetDatabase.LoadAssetAtPath<GameObject>(kTargetPath) != null)
            {
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<GameObject>(kTargetPath));
                EditorUtility.DisplayDialog("已存在",
                    "已经有 " + kTargetPath + " 了，不重复创建。\n要重建请先手动删掉它再点。", "知道了");
                return;
            }

            string templatePath = AssetDatabase.GUIDToAssetPath(kTemplateGuid);
            if (string.IsNullOrEmpty(templatePath))
            {
                EditorUtility.DisplayDialog("找不到模板",
                    "定位不到 GGame 模板（GUID " + kTemplateGuid + "）。\n请确认包内 NRFramework/Templates/GGame.prefab 存在。", "知道了");
                return;
            }

            // 确保 Assets/Resources 目录存在
            if (!AssetDatabase.IsValidFolder("Assets/Resources"))
            {
                AssetDatabase.CreateFolder("Assets", "Resources");
            }

            if (AssetDatabase.CopyAsset(templatePath, kTargetPath))
            {
                AssetDatabase.Refresh();
                EditorGUIUtility.PingObject(AssetDatabase.LoadAssetAtPath<GameObject>(kTargetPath));
                EditorUtility.DisplayDialog("创建成功",
                    "已生成 " + kTargetPath + "\n\n这是你自己的 GGame，可随便改（拖加载界面 / 改结构 / 加子物体），\n但别改 GGame / UICanvas / UICamera 三个名字（框架靠它们启动）。", "好的");
            }
            else
            {
                EditorUtility.DisplayDialog("创建失败", "拷贝失败。\n源：" + templatePath + "\n目标：" + kTargetPath, "知道了");
            }
        }
    }

    /// <summary>
    /// 一键生成默认 12 层的 UILayerConfig 到 EditorSetting 同目录的 Resources 子目录
    /// （默认 Assets/NRFramework/Resources/UILayerConfig.asset）。
    /// 框架 Game.Init 会用 Resources.Load 读它（键名 "UILayerConfig"）—— Unity 下所有 Resources 目录是合并的，
    /// 放哪个 Resources 下都读得到，所以它跟着框架目录走、不必占用使用方的 Assets/Resources。
    /// 没有这份配置则退回内置默认 12 层。
    /// 生成后在 Inspector 按需增 / 减 / 改层（建议末尾增减），改完到 UI管理器点「🔄 刷新层级」同步。
    /// </summary>
    public static class UILayerConfigCreator
    {
        private static string LayerConfigPath => EditorSetting.ResourcesDir + "/UILayerConfig.asset";

        [MenuItem("NRFramework/生成 UILayerConfig", false, 2)]
        public static void CreateUILayerConfig()
        {
            // 全工程找，不只看目标路径：老工程那份还在 Assets/Resources 下，只认路径的话会再建一份，
            // 而两份 UILayerConfig 并存时 Resources.Load 和编辑器侧的 FindAssets 各自挑一份，
            // 表现就是"Inspector 里改了层级，运行起来没生效"。
            string[] exists = AssetDatabase.FindAssets("t:UILayerConfig");
            if (exists != null && exists.Length > 0)
            {
                string existPath = AssetDatabase.GUIDToAssetPath(exists[0]);
                var existConfig = AssetDatabase.LoadAssetAtPath<UILayerConfig>(existPath);
                EditorGUIUtility.PingObject(existConfig);
                Selection.activeObject = existConfig;
                EditorUtility.DisplayDialog("已存在",
                    "工程里已经有一份 UILayerConfig 了：\n" + existPath +
                    "\n\n不重复创建。要改层级直接选中它在 Inspector 改；要重建请先手动删掉再点。", "知道了");
                return;
            }

            // 目标目录在使用方工程里一般不存在，先逐级建出来
            EditorSetting.EnsureFolder(EditorSetting.ResourcesDir);

            // 直接建一份带默认 12 层的配置（Game.Init 的 Resources.Load("UILayerConfig") 会读到它）
            var config = ScriptableObject.CreateInstance<UILayerConfig>();
            config.layers = UILayerConfig.Default();
            AssetDatabase.CreateAsset(config, LayerConfigPath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            EditorGUIUtility.PingObject(config);
            Selection.activeObject = config;
            EditorUtility.DisplayDialog("创建成功",
                "已生成 " + LayerConfigPath + "（默认 12 层）。\n\n在 Inspector 按需增 / 减 / 改层（建议末尾增减），\n改完到【NRFramework ▸ 打开 UI 编辑器】点「🔄 刷新层级」同步。", "好的");
        }
    }
}
