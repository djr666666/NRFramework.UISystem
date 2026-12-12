// https://github.com/NRatel/NRFramework.UI

using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.UI;

namespace NRFramework
{

    /// <summary>
    /// UIView 中定义了界面创建基本过程模板，并提供 Widget 的创建、销毁接口
    /// </summary>

    public abstract partial class UIView
    {
        protected string viewId;
        protected string _loadedPrefabPath;   // 本 View 从哪个 path 加载的 prefab；销毁时据此 ReleasePrefab。behaviour 版创建（不加载）时保持 null，不释放
        public Transform parentTransform;
        protected UIViewBehaviour viewBehaviour;
        public RectTransform rectTransform;
        public GameObject gameObject;

        public Dictionary<string, UIWidget> widgetDict { private set; get; }

        static public event Action<Button> onButtonClickedGlobalEvent;
        static public event Action<Toggle, bool> onToggleValueChangedGlobalEvent;
        static public event Action<Dropdown, int> onDropdownValueChangedGlobalEvent;

        #region 创建关闭接口
        // 从资源加载的创建走异步（只有"加载 UI 预制体"才真正走资源加载/异步）；成功与否经 onCreated(bool) 回传。
        // 编辑器默认加载器是"同步加载+立即回调"，所以编辑器下这里表现等同同步、瞬间完成。
        protected void CreateAsync(string viewId, Transform parentTransform, string prefabPath, Action<bool> onCreated)
        {
            // 走可替换的资源加载器（默认编辑器 AssetDatabase；换 YooAsset 等只需设 UIRes.Loader = 你的实现，不用改这里）
            UIRes.Loader.LoadPrefabAsync(prefabPath, (prefab) =>
            {
                if (prefab == null)
                {
                    Debug.LogError("[NRFramework] 加载 UI 预制体失败，path=" + prefabPath + "（检查路径，或运行时是否已注入 UIRes.Loader）");
                    onCreated?.Invoke(false);
                    return;
                }

                GameObject go = GameObject.Instantiate(prefab);
                _loadedPrefabPath = prefabPath;   // 记住加载来源，销毁时释放（见 OnInternalDestroying）

                UIViewBehaviour viewBehaviour = go.GetComponent<UIViewBehaviour>();
                if (viewBehaviour == null)
                {
                    // 不能只靠 Debug.Assert：它在 Release 包里会被剥离，紧接着 Create 里访问 viewBehaviour.gameObject 直接空引用。
                    Debug.LogError($"[NRFramework] 预制体 \"{prefabPath}\" 根节点上没有 UIPanelBehaviour / UIWidgetBehaviour 组件，无法创建界面。");
                    GameObject.Destroy(go);
                    UIRes.Loader.ReleasePrefab(prefabPath);
                    _loadedPrefabPath = null;
                    onCreated?.Invoke(false);
                    return;
                }

                Create(viewId, parentTransform, viewBehaviour);   // 复用同步的 behaviour 版流水线（不加载）
                onCreated?.Invoke(true);
            });
        }

        protected void Create(string viewId, Transform parentTransform, UIViewBehaviour viewBehaviour)
        {
            this.viewId = viewId;
            this.parentTransform = parentTransform;
            this.viewBehaviour = viewBehaviour;

            OnInternalCreating();
            OnBindCompsAndEvents();
            OnCreating();

            OnInternalCreated();
            OnCreated();
            OnStart();
            OnEnable();
        }

        protected void Destroy()
        {
            //先递归销毁子
            DestroyAllWidgets();

            OnDestroying();
            OnUnbindCompsAndEvents();
            OnInternalDestroying();
            OnInternalDestroyed();
            OnDestroyed();
        }
        #endregion

        #region Widget操作相关接口
        // 三条路子，名字就是它干的事：
        //   BindWidget      —— 界面上已经摆好的子物体，只做包装，不生成任何 GameObject。最常用。
        //   CloneWidget     —— 复制一份模板挂到父节点下（排行榜 item 这类列表）。同步 Instantiate，不走资源加载。
        //   LoadWidgetAsync —— 按路径加载一个独立的 widget 预制体。唯一真正走 UIRes.Loader 的一条，少用。
        //
        // 原来叫 CreateWidget / CreateWidgetAsync / CloneWidgetAsync，名字对不上实现：
        // CreateWidget 一个物体都不创建，CloneWidgetAsync 的函数体和 CreateWidgetAsync 逐行相同、根本没有克隆语义。
        // 三个名字已移除，升级后按上面的对应关系改调用处即可。

        //创建前先查 id。同一个界面里 widgetId 必须唯一，撞号原本是从 Dictionary.Add 抛
        //"An item with the same key has already been added"，既看不出哪个界面也看不出哪个 id。
        //列表项记得各传各的 id，别都用默认的类名。
        private bool CheckWidgetIdAvailable(string widgetId)
        {
            if (string.IsNullOrEmpty(widgetId))
            {
                Debug.LogError($"[NRFramework] 界面 \"{viewId}\" 创建 widget 失败：widgetId 为空。");
                return false;
            }
            if (widgetDict != null && widgetDict.ContainsKey(widgetId))
            {
                Debug.LogError($"[NRFramework] 界面 \"{viewId}\" 下已存在 widgetId \"{widgetId}\"，本次创建被忽略。");
                return false;
            }
            return true;
        }

        private void AddWidget(string widgetId, UIWidget widget)
        {
            if (widgetDict == null) { widgetDict = new Dictionary<string, UIWidget>(); }
            widgetDict[widgetId] = widget;
        }

        /// <summary>绑定界面上已有的子物体，同步、不生成物体、不加载资源。</summary>
        public T BindWidget<T>(string widgetId, Transform parentTransform, UIWidgetBehaviour widgetBehaviour) where T : UIWidget
        {
            if (!CheckWidgetIdAvailable(widgetId)) { return null; }
            if (widgetBehaviour == null)
            {
                Debug.LogError($"[NRFramework] 界面 \"{viewId}\" 绑定 widget \"{widgetId}\" 失败：传入的 UIWidgetBehaviour 为空。");
                return null;
            }

            T widget = Activator.CreateInstance(typeof(T)) as T;
            widget.Create(widgetId, this, parentTransform, widgetBehaviour);

            AddWidget(widgetId, widget);
            return widget;
        }

        /// <summary>复制一份模板挂到 parentTransform 下，同步 Instantiate，不走资源加载。</summary>
        public T CloneWidget<T>(string widgetId, Transform parentTransform, UIWidgetBehaviour templateBehaviour) where T : UIWidget
        {
            if (!CheckWidgetIdAvailable(widgetId)) { return null; }
            if (templateBehaviour == null)
            {
                Debug.LogError($"[NRFramework] 界面 \"{viewId}\" 克隆 widget \"{widgetId}\" 失败：传入的模板 UIWidgetBehaviour 为空。");
                return null;
            }

            GameObject go = GameObject.Instantiate(templateBehaviour.gameObject, parentTransform);
            go.name = widgetId;
            go.SetActive(true);

            UIWidgetBehaviour newBehaviour = go.GetComponent<UIWidgetBehaviour>();
            if (newBehaviour == null)
            {
                // 不能只靠 Debug.Assert：它在 Release 包里会被剥离，紧接着 Create 里访问 viewBehaviour.gameObject 直接空引用。
                Debug.LogError($"[NRFramework] 界面 \"{viewId}\" 克隆 widget \"{widgetId}\" 失败：" +
                               $"克隆体根节点上没有 UIWidgetBehaviour 组件。");
                GameObject.Destroy(go);
                return null;
            }

            T widget = Activator.CreateInstance(typeof(T)) as T;
            widget.Create(widgetId, this, parentTransform, newBehaviour);

            AddWidget(widgetId, widget);
            return widget;
        }

        /// <summary>按路径加载一个独立的 widget 预制体，异步。成功与否经 onCreated(ok, widget) 回传。</summary>
        public void LoadWidgetAsync<T>(string widgetId, Transform parentTransform, string prefabPath, Action<bool, T> onCreated) where T : UIWidget
        {
            if (!CheckWidgetIdAvailable(widgetId)) { onCreated?.Invoke(false, null); return; }

            UIViewBehaviour parentViewBehaviour = parentTransform.GetComponentInParent<UIViewBehaviour>();
            Debug.Assert(viewBehaviour.Equals(parentViewBehaviour));    //必须以当前UIView的元素作为UIWidget的父节点

            T widget = Activator.CreateInstance(typeof(T)) as T;
            widget.CreateAsync(widgetId, this, parentTransform, prefabPath, (ok) =>
            {
                if (!ok) { onCreated?.Invoke(false, null); return; }
                AddWidget(widgetId, widget);
                onCreated?.Invoke(true, widget);
            });
        }

        public T BindWidget<T>(Transform parentTransform, UIWidgetBehaviour widgetBehaviour) where T : UIWidget
        {
            return BindWidget<T>(typeof(T).Name, parentTransform, widgetBehaviour);
        }

        public T BindWidget<T>(string widgetId, UIWidgetBehaviour widgetBehaviour) where T : UIWidget
        {
            return BindWidget<T>(widgetId, widgetBehaviour.transform.parent, widgetBehaviour);
        }

        public T BindWidget<T>(UIWidgetBehaviour widgetBehaviour) where T : UIWidget
        {
            return BindWidget<T>(typeof(T).Name, widgetBehaviour.transform.parent, widgetBehaviour);
        }

        public T CloneWidget<T>(Transform parentTransform, UIWidgetBehaviour templateBehaviour) where T : UIWidget
        {
            return CloneWidget<T>(typeof(T).Name, parentTransform, templateBehaviour);
        }

        public T CloneWidget<T>(string widgetId, UIWidgetBehaviour templateBehaviour) where T : UIWidget
        {
            return CloneWidget<T>(widgetId, templateBehaviour.transform.parent, templateBehaviour);
        }

        public T CloneWidget<T>(UIWidgetBehaviour templateBehaviour) where T : UIWidget
        {
            return CloneWidget<T>(typeof(T).Name, templateBehaviour.transform.parent, templateBehaviour);
        }

        public void LoadWidgetAsync<T>(Transform parentTransform, string prefabPath, Action<bool, T> onCreated) where T : UIWidget
        {
            LoadWidgetAsync<T>(typeof(T).Name, parentTransform, prefabPath, onCreated);
        }

        public void DestroyWidget(string widgetId)
        {
            // 原来这里是两句 Debug.Assert。Assert 在 Release 包里被整个剥掉，紧接着 widgetDict[widgetId]
            // 就抛 KeyNotFoundException（widgetDict 为 null 时则是 NullReferenceException）——编辑器下只看到一行断言，真机上直接崩。
            // 改成取不到就警告返回，和 GetPanel / SetPanelVisible 的处理保持一致。
            UIWidget widget;
            if (widgetDict == null || !widgetDict.TryGetValue(widgetId, out widget))
            {
                Debug.LogWarning($"[NRFramework] 界面 \"{viewId}\" 下不存在 widgetId \"{widgetId}\"，销毁被忽略。");
                return;
            }

            //解除引用
            widgetDict.Remove(widgetId);
            //开始销毁
            widget.Destroy();
        }

        public void DestroyWidget<T>() where T : UIWidget
        {
            DestroyWidget(typeof(T).Name);
        }

        public void DestroyAllWidgets()
        {
            if (widgetDict == null || widgetDict.Count <= 0) { return; }

            List<string> widgetIds = new List<string>();
            foreach (KeyValuePair<string, UIWidget> kvPair in widgetDict)
            {
                widgetIds.Add(kvPair.Key);
            }
            foreach (string widgetId in widgetIds)
            {
                DestroyWidget(widgetId);
            }
            widgetDict = null;
        }

        public UIWidget GetWidget(string widgetId)
        {
            // 原来是 widgetDict[widgetId] 直取：没有这个 widget 就抛 KeyNotFoundException，
            // 一个 widget 都还没建时 widgetDict 还是 null，直接空引用。改成取不到返回 null，
            // 只想判断存在与否请用 ExistWidget。
            UIWidget widget;
            if (widgetDict == null || !widgetDict.TryGetValue(widgetId, out widget))
            {
                Debug.LogWarning($"[NRFramework] 界面 \"{viewId}\" 下不存在 widgetId \"{widgetId}\"，返回 null。");
                return null;
            }
            return widget;
        }

        public T GetWidget<T>(string widgetId) where T : UIWidget
        {
            return GetWidget(widgetId) as T;
        }

        public T GetWidget<T>() where T : UIWidget
        {
            return GetWidget(typeof(T).Name) as T;
        }

        public bool ExistWidget(string widgetId)
        {
            if (widgetDict == null) { return false; }
            return widgetDict.ContainsKey(widgetId);
        }

        #endregion

        #region 反射获取组件相关接口
        public int FindComponent<T>(string compDefine, out T comp) where T : Component
        {
            comp = null;
            if (string.IsNullOrEmpty(compDefine)) { return FindCompErrorCode.COMP_DEFINE_IS_NULL_OR_EMPTY; }

            FieldInfo fieldInfo = this.GetType().GetField(compDefine, BindingFlags.NonPublic | BindingFlags.Instance);
            if (fieldInfo == null) { return FindCompErrorCode.NOT_EXIST_THIS_COMPONENT; }

            T value = fieldInfo.GetValue(this) as T;
            if (value == null) { return FindCompErrorCode.ERROR_CAST_TYPE; }

            comp = value;
            return FindCompErrorCode.OK;
        }

        public int FindWidgetComponent<T>(string[] widgetIds, string compDefine, out T comp) where T : Component
        {
            comp = null;
            if (widgetIds == null || widgetIds.Length <= 0) { return FindCompErrorCode.WIDGETS_ID_IS_NULL_OR_EMPTY; }

            UIView view = this;
            for (int i = 0; i < widgetIds.Length; i++)
            {
                if (view.widgetDict == null) { return FindCompErrorCode.NOT_EXIST_ANY_CHILD_WIDGET; }
                string widgetId = widgetIds[i];
                if (!view.ExistWidget(widgetId)) { return FindCompErrorCode.NOT_EXIST_THIS_CHILD_WIDGET; }
                view = view.GetWidget(widgetId);
            }

            return view.FindComponent<T>(compDefine, out comp);
        }
        #endregion

        #region 组件事件绑定
        protected void BindEvent(Button button)
        {
            button.onClick.AddListener(() =>
            {
                onButtonClickedGlobalEvent?.Invoke(button);
                OnClicked(button);
            });
        }

        protected void BindEvent(Toggle toggle)
        {
            toggle.onValueChanged.AddListener((value) =>
            {
                onToggleValueChangedGlobalEvent?.Invoke(toggle, value);
                OnValueChanged(toggle, value);
            });
        }

        protected void BindEvent(Dropdown dropdown)
        {
            dropdown.onValueChanged.AddListener((value) =>
            {
                onDropdownValueChangedGlobalEvent?.Invoke(dropdown, value);
                OnValueChanged(dropdown, value);
            });
        }

        protected void BindEvent(InputField inputField)
        {
            inputField.onValueChanged.AddListener((value) =>
            {
                OnValueChanged(inputField, value);
            });
        }

        protected void BindEvent(Slider slider)
        {
            slider.onValueChanged.AddListener((value) => { OnValueChanged(slider, value); });
        }

        protected void BindEvent(Scrollbar scrollbar)
        {
            scrollbar.onValueChanged.AddListener((value) => { OnValueChanged(scrollbar, value); });
        }

        protected void BindEvent(ScrollRect scrollRect)
        {
            scrollRect.onValueChanged.AddListener((value) => { OnValueChanged(scrollRect, value); });
        }

        protected void UnbindEvent(Button button)
        {
            button.onClick.RemoveAllListeners();
        }

        protected void UnbindEvent(Toggle toggle)
        {
            toggle.onValueChanged.RemoveAllListeners();
        }

        protected void UnbindEvent(Dropdown dropdown)
        {
            dropdown.onValueChanged.RemoveAllListeners();
        }

        protected void UnbindEvent(InputField inputField)
        {
            inputField.onValueChanged.RemoveAllListeners();
        }

        protected void UnbindEvent(Slider slider)
        {
            slider.onValueChanged.RemoveAllListeners();
        }

        protected void UnbindEvent(Scrollbar scrollbar)
        {
            scrollbar.onValueChanged.RemoveAllListeners();
        }

        protected void UnbindEvent(ScrollRect scrollRect)
        {
            scrollRect.onValueChanged.RemoveAllListeners();
        }
        #endregion

        #region 内部生命周期
        protected internal virtual void OnInternalCreating()
        {
            this.rectTransform = viewBehaviour.gameObject.GetComponent<RectTransform>();
            this.gameObject = viewBehaviour.gameObject;

            if (rectTransform.parent != parentTransform)
            {
                rectTransform.SetParent(parentTransform, false);
            }
        }

        protected internal virtual void OnInternalCreated() { }

        protected internal virtual void OnInternalDestroying()
        {
            GameObject.Destroy(gameObject);

            // 释放加载的 prefab（YooAsset/Addressables 靠这个防泄漏；Resources/AssetDatabase 版为空实现，无副作用）
            if (!string.IsNullOrEmpty(_loadedPrefabPath))
            {
                UIRes.Loader.ReleasePrefab(_loadedPrefabPath);
                _loadedPrefabPath = null;
            }

            gameObject = null;
            rectTransform = null;
            viewBehaviour = null;
            parentTransform = null;
            viewId = null;

            widgetDict = null;
        }

        protected internal virtual void OnInternalDestroyed() { }

        #endregion

        #region 子类生命周期
        /// <summary>
        /// 子类在此完成自身特有创建内容
        /// </summary>
        protected virtual void OnCreating() { }

        /// <summary>
        /// 绑定组件变量和事件（自动生成）
        /// </summary>
        protected virtual void OnBindCompsAndEvents() { }

        /// <summary>
        /// 创建完成
        /// </summary>
        protected virtual void OnCreated() { }


        protected virtual void OnStart() { }


        protected virtual void OnEnable() { }



        protected virtual void OnAddApplicationPause(Action<bool> add) => viewBehaviour.onApplicationPause += add;

        protected virtual void OnRemoveApplicationPause(Action<bool> remove) => viewBehaviour.onApplicationPause -= remove;

        protected virtual void OnAddApplicationFocus(Action<bool> add) => viewBehaviour.onApplicationFocus += add;

        protected virtual void OnRemovedApplicationFocus(Action<bool> remove) => viewBehaviour.onApplicationFocus -= remove;


        /// <summary>Upadte</summary>
        protected virtual void OnAddUpdate(Action add) { if (viewBehaviour != null) viewBehaviour.onUpdate += add; }

        /// <summary>取消Upadte </summary>
        protected virtual void OnRemoveUpdate(Action remove) { if (viewBehaviour != null) viewBehaviour.onUpdate -= remove; }

        /// <summary>Upadte</summary>
        protected virtual void OnAddFixUpdate(Action add) { if (viewBehaviour != null) viewBehaviour.onFixUpdate += add; }

        /// <summary>取消Upadte </summary>
        protected virtual void OnRemoveFixUpdate(Action remove) { if (viewBehaviour != null) viewBehaviour.onFixUpdate -= remove; }

        protected virtual void OnClicked(Button button) { }

        protected virtual void OnValueChanged(Toggle toggle, bool value) { }

        protected virtual void OnValueChanged(Dropdown dropdown, int value) { }

        protected virtual void OnValueChanged(InputField inputField, string value) { }

        protected virtual void OnValueChanged(Slider slider, float value) { }

        protected virtual void OnValueChanged(Scrollbar scrollbar, float value) { }

        protected virtual void OnValueChanged(ScrollRect scrollRect, Vector2 value) { }

        /// <summary>
        /// 子类在此完成自身特有关闭（清理）内容
        /// </summary>
        protected virtual void OnDestroying() { }

        /// <summary>
        /// 解除组件变量和事件（自动生成）
        /// </summary>
        protected virtual void OnUnbindCompsAndEvents() { }

        /// <summary>
        /// 关闭完成
        /// </summary>
        protected virtual void OnDestroyed() { }




        #endregion
    }
}
