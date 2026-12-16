using System;
using System.Reflection;
using NRFramework;
using UnityEngine;

public class Main : MonoBehaviour
{
    private void Awake()
    {
        Game.Instance.Init();
    }
    void Start()
    {
       OpenUI_Local<Ui_TEST_12121_Temp>();
    }

    // ========== 按类型开（代码里知道要开哪个界面）==========

    // 异步开面板：加载完成回调里拿到 panel。成功 success=true + panel；失败 success=false + null。
    public static void OpenUI_Local<T>(Action<T> onOpened = null) where T : UIPanel
    {
        var csName = typeof(T).Name;
        string result = csName.Replace("_Temp", "");
        if (!UIPathConstants.UIInfoDictionary.TryGetValue(result, out var info))
        {
            UnityEngine.Debug.LogError($"[UI] 没有 {result} 的记录，先到 UI 管理器扫描并生成路径常量");
            onOpened?.Invoke(null);
            return;
        }

        var uiroot = Game.Instance.uiRoots[info.layer];
        // 第三个参数是 sortingOrder。不传会走运行时自动发号，UI 管理器里排好的序号就不生效了
        uiroot.uI.CreatePanelAsync<T>(csName, info.path, info.order, (success, uiPanel) =>
        {
            if (!success) { onOpened?.Invoke(null); return; }
            uiPanel.gameObject.transform.SetParent(uiroot.obj.transform);
            onOpened?.Invoke(uiPanel);
        });
    }

    public static void CloseUI_Local<T>() where T : UIPanel
    {
        var csName = typeof(T).Name;
        string result = csName.Replace("_Temp", "");
        if (!UIPathConstants.UIInfoDictionary.TryGetValue(result, out var info)) { return; }
        Game.Instance.uiRoots[info.layer].uI.ClosePanel<T>();
    }

    // ========== 按跳转ID 开（界面由策划表决定：红点 / 公告 / 引导指向）==========

    // 反射只用来把泛型参数 T 定出来，定完就转交给上面的 OpenUI_Local<T>，不重复一套开面板逻辑。
    // 缓存 MethodInfo：GetMethod 每次都要扫一遍成员表，引导、红点这种地方会频繁调。
    private static MethodInfo sOpenGeneric;

    /// <summary>
    /// 按跳转ID 开面板。类名约定 = 预制体名 + "_Temp"。
    /// 回调只能给到 UIPanel —— 编译期手上只有一个 int，拿不到具体类型。
    /// </summary>
    public static void OpenUI_ById(int jumpId, Action<UIPanel> onOpened = null)
    {
        if (!UIPathConstants.UIInfoByJumpId.TryGetValue(jumpId, out var info))
        {
            UnityEngine.Debug.LogError($"[UI] 跳转ID {jumpId} 查不到界面，检查策划表或重新生成路径常量");
            onOpened?.Invoke(null);
            return;
        }

        // 面板逻辑类和这里在同一个程序集时 Type.GetType 找得到；分了程序集要带程序集名，
        // 或者自己维护一张 名字 → Type 的表
        var type = Type.GetType(info.name + "_Temp");
        if (type == null || !typeof(UIPanel).IsAssignableFrom(type))
        {
            UnityEngine.Debug.LogError($"[UI] 找不到类型 {info.name}_Temp（类名没按约定？IL2CPP 裁剪了？）");
            onOpened?.Invoke(null);
            return;
        }

        sOpenGeneric = sOpenGeneric ?? typeof(Main).GetMethod(nameof(OpenUIByIdImpl),
            BindingFlags.NonPublic | BindingFlags.Static);
        sOpenGeneric.MakeGenericMethod(type).Invoke(null, new object[] { onOpened });
    }

    //桥接：把 Action<UIPanel> 包成 OpenUI_Local 要的 Action<T>
    private static void OpenUIByIdImpl<T>(Action<UIPanel> onOpened) where T : UIPanel
    {
        OpenUI_Local<T>(panel => onOpened?.Invoke(panel));
    }

    /// <summary>
    /// 按跳转ID 关面板。这边不用反射：ClosePanel 有收字符串 panelId 的非泛型重载，
    /// 而 panelId 就是类名，等于预制体名 + "_Temp"。
    /// </summary>
    public static void CloseUI_ById(int jumpId)
    {
        if (!UIPathConstants.UIInfoByJumpId.TryGetValue(jumpId, out var info)) { return; }
        Game.Instance.uiRoots[info.layer].uI.ClosePanel(info.name + "_Temp");
    }
}
