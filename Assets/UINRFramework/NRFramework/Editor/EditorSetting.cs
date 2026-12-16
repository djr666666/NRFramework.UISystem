// https://github.com/NRatel/NRFramework.UI

using UnityEngine;
using UnityEditor;
using System.Collections.Generic;
using System.IO;

namespace NRFramework
{
    public class EditorSetting : ScriptableObject
    {
        public bool enableOpElementHierarchy = true;

     

        // UI类生成根目录（相对于 Application.dataPath）
        // 将在相对路径下创建对应基类。
        // 将在相对路径下创建快捷类。创建后应自行改名（避免覆盖）。
        public string generatedBaseUIRootDir = "Project/Scripts/Gui/UIPanelBase";
        public string generatedTempUIRootDir = "Project/Scripts/Gui/UIPanel";

        //Project/Prefabs/Gui  自己改的文件夹路径   确保这个地址能找到 预制体
        public string uiPrefabRootDir = "Project/Prefabs/Gui";
        // 配置 asset 存到【使用方项目】的 Assets 下——不能指向包目录：
        //   UPM 引入后本框架在 Packages/ 下（只读），且使用方 Assets 里没有 UINRFramework 目录，
        //   原来硬编码 "Assets/UINRFramework/NRFramework/Editor/..." 会因目录不存在导致 CreateAsset 失败。
        //   改到中性的 Assets/NRFramework/，并在创建前自动建目录。
        // 这只是【首次新建】的落点。已经存在的那份以它实际所在位置为准（见 Instance 的第二步查找），
        // 所以使用方把整个 NRFramework 目录挪到别处也不会失联。
        private const string kDefaultAssetPath = "Assets/NRFramework/EditorSetting.asset";


        private static EditorSetting sm_Instance = null;
        public static EditorSetting Instance
        {
            get
            {
                if (sm_Instance == null)
                {
                    sm_Instance = AssetDatabase.LoadAssetAtPath<EditorSetting>(kDefaultAssetPath);
#if UNITY_EDITOR
                    // 不在默认位置：全工程找一份。使用方把 NRFramework 目录整个挪走后，
                    // 原来会直接当成"没有配置"再建一份新的，旧配置连同路径设置一起失效。
                    if (sm_Instance == null)
                    {
                        string[] guids = AssetDatabase.FindAssets("t:EditorSetting");
                        for (int i = 0; i < guids.Length && sm_Instance == null; i++)
                        {
                            sm_Instance = AssetDatabase.LoadAssetAtPath<EditorSetting>(AssetDatabase.GUIDToAssetPath(guids[i]));
                        }
                    }

                    if (sm_Instance == null)
                    {
                        sm_Instance = CreateInstance<EditorSetting>();
                        // 目标目录在使用方项目里可能不存在，先建再创建 asset（否则 CreateAsset 失败）
                        EnsureFolder(Path.GetDirectoryName(kDefaultAssetPath).Replace('\\', '/'));
                        AssetDatabase.CreateAsset(sm_Instance, kDefaultAssetPath);
                        AssetDatabase.SaveAssets();
                    }
#else
                    Debug.Assert(sm_Instance != null);
#endif
                }
                return sm_Instance;
            }
        }

        /// <summary>
        /// EditorSetting.asset 所在目录（默认 "Assets/NRFramework"）= 框架在使用方工程里的落脚点。
        /// UI 管理器的 UIConfig.json / path_config.json / UIPath.cs 都挂在这个目录下，
        /// 这样框架自己产出的东西集中在一处，不再散落到使用方的 Assets/Resources 里。
        /// </summary>
        public static string RootDir
        {
            get
            {
                string path = AssetDatabase.GetAssetPath(Instance);
                if (string.IsNullOrEmpty(path)) { path = kDefaultAssetPath; }
                return Path.GetDirectoryName(path).Replace('\\', '/');
            }
        }

        /// <summary>
        /// RootDir 下的 Resources 子目录。UILayerConfig 必须待在【某个】Resources/ 下
        /// （运行时 Game.Init 走 Resources.Load&lt;UILayerConfig&gt;("UILayerConfig") 读它），
        /// 所以它只能挪到这里，不能跟其它三份一样直接放 RootDir。
        /// </summary>
        public static string ResourcesDir => RootDir + "/Resources";

        /// <summary>
        /// 确保资产目录存在（逐级创建）。AssetDatabase.CreateAsset / MoveAsset 遇到不存在的目录会直接失败，
        /// 而使用方工程里这些目录基本都不存在。
        /// </summary>
        public static string EnsureFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder)) { return folder; }

            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
            return folder;
        }

#if UNITY_EDITOR
        // ⚠ 菜单名里【不能出现 "/"】—— Unity 把它当子菜单分隔符。
        // 之前 "创建 GGame（拷到 Assets/Resources）" 就被拆成了两级，得一路往右点才点得到。
        // priority 1/2/3 是"生成三件套"的固定顺序；和后面的功能项之间靠 >=11 的间隔自动出分隔线。
        [MenuItem("NRFramework/生成 EditorSetting", false, 1)]
        public static void CreateOrSelect()
        {
            // Instance 本身就是「没有就建一份」，所以这个菜单既是生成也是定位
            EditorGUIUtility.PingObject(Instance);
            Selection.activeObject = Instance;
        }
#endif
    }
}
