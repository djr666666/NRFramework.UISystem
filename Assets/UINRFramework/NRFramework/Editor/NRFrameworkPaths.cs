using System.IO;
using UnityEditor;
using UnityEngine;

namespace NRFramework
{
    /// <summary>
    /// 把框架的生成物从老位置搬到 EditorSetting.asset 所在目录。
    ///
    /// 1.5.0 之前这四份东西全写死在 Assets/Resources 下，混在使用方自己的资源里：
    ///   · UIConfig.json / path_config.json —— 编辑器数据，File.ReadAllText 直读，根本不经 Resources.Load，
    ///     放在 Resources 下只会被原样打进包体；
    ///   · UIPath.cs —— 是个脚本，Resources 更不是它该待的地方；
    ///   · UILayerConfig.asset —— 这个确实要被 Resources.Load 读，所以不能离开 Resources，
    ///     只是从使用方的 Assets/Resources 挪到框架自己的 Resources 子目录（Unity 下所有 Resources 目录是合并的，
    ///     Resources.Load("UILayerConfig") 照常读到）。
    ///
    /// 打开 UI 管理器时自动搬一次，也可以从菜单手动触发。用 MoveAsset 而不是复制删除，GUID 和 .meta 都保住。
    /// </summary>
    public static class NRFrameworkPaths
    {
        private const string kLegacyDir = "Assets/Resources";

        // 和上面的"生成/打开"隔开：这是出问题才用的维护命令，日常不该挡路
        [MenuItem("NRFramework/整理框架文件", false, 40)]
        public static void MigrateMenu()
        {
            int moved = MigrateLegacyAssets();
            EditorUtility.DisplayDialog(moved > 0 ? "整理完成" : "无需整理",
                moved > 0
                    ? $"已把 {moved} 份文件搬到 {EditorSetting.RootDir}（UILayerConfig 在其 Resources 子目录）。"
                    : $"{kLegacyDir} 下没有需要搬运的框架文件。\n（GGame.prefab 按约定留在 Resources，不动它。）",
                "好的");
        }

        /// <summary>搬运老位置残留的文件，返回实际搬动的份数。没有老文件时什么都不做。</summary>
        public static int MigrateLegacyAssets()
        {
            string root = EditorSetting.RootDir;

            // 已经在目标目录里（新工程、或搬过一次了）就不会进 Move 的实际分支，这里零开销
            int moved = 0;
            moved += Move(kLegacyDir + "/UIConfig.json", root + "/UIConfig.json");
            moved += Move(kLegacyDir + "/path_config.json", root + "/path_config.json");
            moved += Move(kLegacyDir + "/UIPath.cs", root + "/UIPath.cs");
            moved += Move(kLegacyDir + "/UILayerConfig.asset", EditorSetting.ResourcesDir + "/UILayerConfig.asset");

            if (moved > 0)
            {
                AssetDatabase.Refresh();
                Debug.Log($"[NRFramework] 已把 {moved} 份框架文件从 {kLegacyDir} 搬到 {root}" +
                          $"（UILayerConfig 在 {EditorSetting.ResourcesDir}）。GGame.prefab 按约定留在 Resources。");
            }
            return moved;
        }

        private static int Move(string from, string to)
        {
            if (!File.Exists(from)) { return 0; }

            // 两边都有：没法判断哪份是使用方正在用的，搬过去会盖掉一份配置（层级、备注、跳转ID 全在里面）。
            // 这种情况只可能是手工拷过，交给人处理。
            if (File.Exists(to))
            {
                Debug.LogWarning($"[NRFramework] \"{from}\" 和 \"{to}\" 同时存在，没有自动搬运。" +
                                 $"请确认哪份是在用的，删掉另一份。");
                return 0;
            }

            EditorSetting.EnsureFolder(Path.GetDirectoryName(to).Replace('\\', '/'));

            string error = AssetDatabase.MoveAsset(from, to);
            if (!string.IsNullOrEmpty(error))
            {
                Debug.LogError($"[NRFramework] 搬运 \"{from}\" → \"{to}\" 失败：{error}");
                return 0;
            }
            return 1;
        }
    }
}
