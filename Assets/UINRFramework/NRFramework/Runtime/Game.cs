using System.Collections.Generic;
using UnityEngine;

namespace NRFramework
{
    public class Game : SingletonNRT<Game>
    {
        public Dictionary<int, UIRoots> uiRoots = new Dictionary<int, UIRoots>();
        public class UIRoots
        {
            public string LayerName;
            public GameObject obj;
            public UIRoot uI;
        }

        private Game() { }

        /// <summary>
        /// 初始化 UI 框架启动项。层级从 UILayerConfig 读（使用方某个 Resources/ 下的 UILayerConfig.asset）；
        /// 没配置就用内置默认 12 层（与原框架完全一致）。加/改层只改那份 SO，这里不用动。
        /// </summary>
        public void Init()
        {
            // Game 是单例、跨场景活着，切场景后再调一次 Init 很常见（启动脚本挂在场景里就会重进）。
            // 不拦的话 uiRoots.Add 会抛 ArgumentException，而且层级 GameObject 会再铺一整套。
            // 只报警告不抛错：重复初始化是接入失误，不该让游戏起不来。
            if (uiRoots.Count > 0)
            {
                Debug.LogWarning($"[NRFramework] Game.Init() 已经执行过了（当前 {uiRoots.Count} 层），本次调用被忽略。" +
                                 $"Game 是跨场景单例，整个进程只需初始化一次。");
                return;
            }

            var config = Resources.Load<UILayerConfig>("UILayerConfig");
            var layers = (config != null && config.layers != null && config.layers.Count > 0)
                         ? config.layers
                         : UILayerConfig.Default();

            for (int i = 0; i < layers.Count; i++)
            {
                var L = layers[i];

                // ⚠ 保持原框架的两套名：UIRoot 的 rootId 带下划线("_WorldScene")、layer GameObject 名不带("WorldScene")
                UIRoot root = UIManager.Instance.CreateRoot("_" + L.name, L.startOrder, L.endOrder);
                // 区间配错时 CreateRoot 会报错返回 null。跳过这一层，别把 null 存进 uiRoots——
                // 否则真正的报错会被后面一堆「uI 为空」的空引用淹掉。
                if (root == null) { continue; }

                var obj = new GameObject(L.name);
                obj.transform.SetParent(UIManager.Instance.uiCanvas.transform);
                obj.transform.SetSiblingIndex(i);
                obj.transform.localPosition = new Vector3(0, 0, 0);
                obj.transform.localScale = new Vector3(1.0f, 1.0f, 1.0f);

                RectTransform rectTransform = obj.GetComponent<RectTransform>();
                if (rectTransform == null) rectTransform = obj.AddComponent<RectTransform>();
                // 全屏拉伸适配（照搬原 Init）
                rectTransform.anchorMin = Vector2.zero;
                rectTransform.anchorMax = Vector2.one;
                rectTransform.offsetMin = Vector2.zero;
                rectTransform.offsetMax = Vector2.zero;
                rectTransform.pivot = new Vector2(0.5f, 0.5f);
                rectTransform.localPosition = Vector3.zero;

                uiRoots.Add(i, new UIRoots { LayerName = L.name, obj = obj, uI = root });
            }

            Debug.Log($"<color=#FFFB04>--->初始化 UI 框架成功（{layers.Count} 层）<---</color>");
        }
    }
}
