using System.Collections.Generic;
using UnityEngine;

namespace NRFramework
{
    /// <summary>
    /// UI 层级配置（单一数据源）。放使用方某个 Resources/ 目录下、命名 UILayerConfig.asset；
    /// Game.Init 与 UI 管理器都读它；没配置则用内置 Default() 的 12 层（与原框架完全一致）。
    /// 约定：list 顺序 = 层级从低到高，【下标就是层级 id】（业务 uiRoots[id]、生成的 xxx_UIlayer 都用它）；
    ///       order 区间必须递增、不重叠。
    /// </summary>
    [CreateAssetMenu(menuName = "NRFramework/UILayerConfig", fileName = "UILayerConfig")]
    public class UILayerConfig : ScriptableObject
    {
        [System.Serializable]
        public class Layer
        {
            public string name;         // 层名（不带下划线，如 WorldScene）——UIRoot 会加 "_" 前缀
            public int startOrder;
            public int endOrder;
            public string displayName;  // 编辑器里显示的中文名（如 世界场景层）
            public Color color = new Color(0.55f, 0.58f, 0.62f);  // 编辑器色条 / chip 颜色
        }

        public List<Layer> layers = new List<Layer>();

#if UNITY_EDITOR
        // 新建的 SO 是空的 → 在 Inspector 右上角「⋮」菜单点这个，一键填入默认 12 层再改，省得手敲
        [ContextMenu("填入默认 12 层")]
        void FillDefaultLayers()
        {
            layers = Default();
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif

        /// <summary>
        /// 内置默认 12 层。区间宽度：三个世界层各 200，其余各 500。
        /// 之所以给这么宽 —— 每个面板实际占 thickness + 1 个号，一层能同时存在的面板数 ≈ 区间宽度 / (thickness + 1)。
        /// 原来的 50 / 100 在弹窗层很容易被塞满，而 sortingOrder 是 int，号段留宽不花任何运行时代价。
        /// 世界层放的是血条、地面标记这类跟随物体的 UI，数量多但层内不需要再细分，200 足够。
        /// </summary>
        public static List<Layer> Default() => new List<Layer>
        {
            new Layer { name="WorldScene",   startOrder=0,    endOrder=199,  displayName="世界场景层", color=new Color(0.30f,0.72f,0.65f) },
            new Layer { name="WorldObject",  startOrder=200,  endOrder=399,  displayName="世界物体层", color=new Color(0.40f,0.60f,0.85f) },
            new Layer { name="WorldEffect",  startOrder=400,  endOrder=599,  displayName="世界特效层", color=new Color(0.55f,0.75f,0.40f) },
            new Layer { name="DragLayer",    startOrder=600,  endOrder=1099, displayName="拖拽层",     color=new Color(0.60f,0.60f,0.66f) },
            new Layer { name="MainLayer",    startOrder=1100, endOrder=1599, displayName="主界面层",   color=new Color(0.29f,0.62f,1.00f) },
            new Layer { name="ScreenLayer",  startOrder=1600, endOrder=2099, displayName="全屏界面层", color=new Color(0.18f,0.83f,0.75f) },
            new Layer { name="ModalLayer",   startOrder=2100, endOrder=2599, displayName="模态弹窗层", color=new Color(0.65f,0.55f,0.98f) },
            new Layer { name="PopLayer",     startOrder=2600, endOrder=3099, displayName="普通弹窗层", color=new Color(0.97f,0.47f,0.73f) },
            new Layer { name="GuideLayer",   startOrder=3100, endOrder=3599, displayName="新手引导层", color=new Color(0.22f,0.77f,0.81f) },
            new Layer { name="TopLayer",     startOrder=3600, endOrder=4099, displayName="顶层通知",   color=new Color(0.49f,0.55f,1.00f) },
            new Layer { name="LoadingLayer", startOrder=4100, endOrder=4599, displayName="加载界面层", color=new Color(0.94f,0.53f,0.24f) },
            new Layer { name="CursorLayer",  startOrder=4600, endOrder=5099, displayName="鼠标光标层", color=new Color(0.55f,0.58f,0.62f) },
        };
    }
}
