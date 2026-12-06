// Tools > Mimoket > MMD Mode Settings
#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using VRC.SDKBase;
using nadena.dev.modular_avatar.core;
using TrackingType = VRC.SDKBase.VRC_AnimatorTrackingControl.TrackingType;

namespace Mimoket.Tools
{
    public class MMDModeSettingsWindow : EditorWindow
    {
        private const string PrefabPath = "Assets/Mimoket/MMD-ModeSettings/MMD Mode.prefab";
        private const string PrefabPathSuffix = "Mimoket/MMD-ModeSettings/MMD Mode.prefab";
        private const string EmptyClipPath = "Assets/Mimoket/MMD-ModeSettings/_Empty.anim";
        private const string EmptyClipPathSuffix = "Mimoket/MMD-ModeSettings/_Empty.anim";
        private const string ObjectName = "MMD Mode";
        private const string StateOnName = "MMD-Mode On";
        private const string StateOffName = "MMD-Mode Off";
        private const string ParamInStation = "InStation";
        private const string ParamMMDMode = "MMDMode";
        private const string LangPrefKey = "Mimoket.MMDModeSettings.Language";

        private VRCAvatarDescriptor avatar;
        private AnimatorController baseLayer;
        private bool skipPrefab;
        private string baseSource = ""; // 使用中の外部システム名(なければ空)
        private bool fxWriteDefaultsOn;
        private int langIndex;
        private bool needRefresh;      // FXチェックの再計算要求
        private bool hasStatesCache;   // Layoutイベントで更新(Layout/Repaintの不一致防止)
        private bool hasPrefabCache;

        [MenuItem("Tools/Mimoket/MMD Mode Settings")]
        private static void Open()
        {
            GetWindow<MMDModeSettingsWindow>("MMD Mode Settings");
        }

        // =====================================================
        // 多言語対応 (0:ja 1:en 2:ko 3:zh-Hans 4:zh-Hant)
        // =====================================================

        private static readonly string[] LangNames = { "日本語", "English", "한국어", "简体中文", "繁體中文" };

        private static readonly Dictionary<string, string[]> Texts = new Dictionary<string, string[]>
        {
            { "detected", new[] {
                "「{0}」のMA Merge Animatorのコントローラーを使用しています。",
                "Using the controller from the MA Merge Animator on \"{0}\".",
                "\"{0}\"의 MA Merge Animator의 컨트롤러를 사용합니다.",
                "正在使用“{0}”的 MA Merge Animator 的控制器。",
                "正在使用「{0}」的 MA Merge Animator 的控制器。" } },
            { "dlgAlready", new[] {
                "このアバターは設定済みです。再度設定しますか？",
                "This avatar is already set up. Set it up again?",
                "이 아바타는 이미 설정되어 있습니다. 다시 설정하시겠습니까?",
                "此 Avatar 已经设置完成。是否再次进行设置？",
                "此 Avatar 已經設定完成。是否再次進行設定？" } },
            { "btnStop", new[] { "やめる", "Cancel", "취소", "取消", "取消" } },
            { "skipPrefab", new[] {
                "非推奨：メニューにボタンを追加しない（MMD Modeのプレハブを置かない）",
                "Not recommended: don't add a menu button (don't place the MMD Mode prefab)",
                "비권장: 메뉴에 버튼을 추가하지 않음 (MMD Mode 프리팹을 배치하지 않음)",
                "不推荐：不在菜单中添加按钮（不放置 MMD Mode 预制件）",
                "不建議：不在選單中新增按鈕（不放置 MMD Mode 預製物件）" } },
            { "applied", new[] {
                "すでに設定されています。",
                "Already set up.",
                "이미 설정되어 있습니다.",
                "已经设置完成。",
                "已經設定完成。" } },
            { "fxWd", new[] {
                "FXレイヤーにWrite DefaultsがONのステートがあります。MMD ModeのステートはWrite Defaults OFFで作成されるため、動作に影響する可能性があります。",
                "Some states in the FX layer have Write Defaults ON. The MMD Mode states are created with Write Defaults OFF, which may cause unexpected behavior.",
                "FX 레이어에 Write Defaults가 ON인 스테이트가 있습니다. MMD Mode 스테이트는 Write Defaults OFF로 생성되므로 동작에 영향을 줄 수 있습니다.",
                "FX 层中有 Write Defaults 为 ON 的状态。MMD Mode 的状态将以 Write Defaults OFF 创建，可能会影响动作表现。",
                "FX 層中有 Write Defaults 為 ON 的狀態。MMD Mode 的狀態將以 Write Defaults OFF 建立，可能會影響動作表現。" } },
            { "dlgNeedInput", new[] {
                "AvatarとBase Layerを設定してください。",
                "Please set both Avatar and Base Layer.",
                "Avatar와 Base Layer를 설정해 주세요.",
                "请设置 Avatar 和 Base Layer。",
                "請設定 Avatar 與 Base Layer。" } },
            { "dlgNeedAvatar", new[] {
                "Avatarを設定してください。",
                "Please set the Avatar.",
                "Avatar를 설정해 주세요.",
                "请设置 Avatar。",
                "請設定 Avatar。" } },
            { "btnApply", new[] { "設定する", "Apply", "설정하기", "进行设置", "進行設定" } },
            { "btnPlace", new[] {
                "MMD Modeプレハブを置く", "Place MMD Mode Prefab", "MMD Mode 프리팹 배치", "放置 MMD Mode 预制件", "放置 MMD Mode 預製物件" } },
            { "btnDeletePrefab", new[] {
                "MMD Modeプレハブを消す", "Delete MMD Mode Prefab", "MMD Mode 프리팹 삭제", "删除 MMD Mode 预制件", "刪除 MMD Mode 預製物件" } },
            { "btnRemove", new[] { "解除する", "Remove", "해제하기", "解除设置", "解除設定" } },
            { "btnCancel", new[] { "キャンセル", "Cancel", "취소", "取消", "取消" } },
            { "dlgPackages", new[] {
                "Packages内のコントローラーは編集できません。\nAssets内にコピーしたものをBase Layerに設定してください。",
                "Controllers inside Packages cannot be edited.\nCopy it into Assets and set that copy as the Base Layer.",
                "Packages 안의 컨트롤러는 편집할 수 없습니다.\nAssets 안에 복사한 것을 Base Layer에 설정해 주세요.",
                "无法编辑 Packages 内的控制器。\n请将其复制到 Assets 内，并设置为 Base Layer。",
                "無法編輯 Packages 內的控制器。\n請將其複製到 Assets 內，並設定為 Base Layer。" } },
            { "dlgPrefabMissing", new[] {
                "プレハブが見つかりません。\n{0} を確認してください。",
                "Prefab not found.\nPlease check {0}.",
                "프리팹을 찾을 수 없습니다.\n{0}을(를) 확인해 주세요.",
                "找不到预制件。\n请检查 {0}。",
                "找不到預製物件。\n請檢查 {0}。" } },
            { "dlgClipMissing", new[] {
                "_Empty.anim が見つかりません。\n{0} を確認してください。",
                "_Empty.anim not found.\nPlease check {0}.",
                "_Empty.anim을(를) 찾을 수 없습니다.\n{0}을(를) 확인해 주세요.",
                "找不到 _Empty.anim。\n请检查 {0}。",
                "找不到 _Empty.anim。\n請檢查 {0}。" } },
            { "dlgNoLayer", new[] {
                "Base Layerにレイヤーがありません。",
                "The Base Layer has no layers.",
                "Base Layer에 레이어가 없습니다.",
                "Base Layer 中没有层。",
                "Base Layer 中沒有層。" } },
            { "dlgRemoveConfirm", new[] {
                "MMD Modeの設定を解除します。よろしいですか？",
                "This will remove the MMD Mode setup. Continue?",
                "MMD Mode 설정을 해제합니다. 계속하시겠습니까?",
                "将解除 MMD Mode 的设置。是否继续？",
                "將解除 MMD Mode 的設定。是否繼續？" } },
            { "logApplied", new[] {
                "[MMD Mode Settings] 設定が完了しました。",
                "[MMD Mode Settings] Setup completed.",
                "[MMD Mode Settings] 설정이 완료되었습니다.",
                "[MMD Mode Settings] 设置已完成。",
                "[MMD Mode Settings] 設定已完成。" } },
            { "logRemoved", new[] {
                "[MMD Mode Settings] 設定を解除しました。",
                "[MMD Mode Settings] Setup removed.",
                "[MMD Mode Settings] 설정을 해제했습니다.",
                "[MMD Mode Settings] 已解除设置。",
                "[MMD Mode Settings] 已解除設定。" } },
        };

        private string T(string key, params object[] args)
        {
            string text = Texts.TryGetValue(key, out var arr) ? arr[langIndex] : key;
            return args.Length > 0 ? string.Format(text, args) : text;
        }

        // Unityのエディタ言語に基づく既定言語(未対応なら英語)
        private static int DetectLanguage()
        {
            SystemLanguage lang = Application.systemLanguage;
            try
            {
                var type = typeof(EditorWindow).Assembly.GetType("UnityEditor.LocalizationDatabase");
                var prop = type?.GetProperty("currentEditorLanguage",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);
                if (prop != null) lang = (SystemLanguage)prop.GetValue(null);
            }
            catch { /* 取得できなければOS言語で判定 */ }

            switch (lang)
            {
                case SystemLanguage.Japanese: return 0;
                case SystemLanguage.Korean: return 2;
                case SystemLanguage.Chinese:
                case SystemLanguage.ChineseSimplified: return 3;
                case SystemLanguage.ChineseTraditional: return 4;
                default: return 1;
            }
        }

        // =====================================================
        // UI
        // =====================================================

        private void OnEnable()
        {
            langIndex = EditorPrefs.HasKey(LangPrefKey) ? EditorPrefs.GetInt(LangPrefKey) : DetectLanguage();
            langIndex = Mathf.Clamp(langIndex, 0, LangNames.Length - 1);
        }

        private void OnFocus()
        {
            needRefresh = true;
            Repaint();
        }

        private void OnGUI()
        {
            // 表示を左右する判定はLayoutイベントでだけ更新する
            if (Event.current.type == EventType.Layout)
            {
                if (needRefresh) { RefreshFx(); needRefresh = false; }
                hasStatesCache = HasStates(baseLayer);
                hasPrefabCache = HasPrefabObject();
            }

            // 右上: Language
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                GUILayout.Label("Language", GUILayout.ExpandWidth(false));
                EditorGUI.BeginChangeCheck();
                int newIndex = EditorGUILayout.Popup(langIndex, LangNames, GUILayout.Width(100));
                if (EditorGUI.EndChangeCheck())
                {
                    langIndex = newIndex;
                    EditorPrefs.SetInt(LangPrefKey, langIndex);
                }
            }

            EditorGUILayout.Space();

            EditorGUI.BeginChangeCheck();
            avatar = (VRCAvatarDescriptor)EditorGUILayout.ObjectField("Avatar", avatar, typeof(VRCAvatarDescriptor), true);
            if (EditorGUI.EndChangeCheck() && avatar != null)
            {
                // アバターを選んだらBaseレイヤーを自動入力
                baseLayer = ResolveBaseController(avatar, out baseSource);
                needRefresh = true;
            }

            if (!string.IsNullOrEmpty(baseSource))
            {
                EditorGUILayout.HelpBox(T("detected", baseSource), MessageType.Info);
            }

            baseLayer = (AnimatorController)EditorGUILayout.ObjectField("Base Layer", baseLayer, typeof(AnimatorController), false);

            EditorGUILayout.Space();

            skipPrefab = EditorGUILayout.ToggleLeft(T("skipPrefab"), skipPrefab);

            EditorGUILayout.Space();

            // 警告(押せなくはならない)
            if (hasStatesCache)
            {
                EditorGUILayout.HelpBox(T("applied"), MessageType.Warning);
            }
            if (avatar != null && fxWriteDefaultsOn)
            {
                EditorGUILayout.HelpBox(T("fxWd"), MessageType.Warning);
            }

            // 設定する(設定済みの部分はスキップ)
            if (GUILayout.Button(T("btnApply"), GUILayout.Height(30)))
            {
                Apply();
            }

            // プレハブ: アバター直下にあれば「消す」、なければ「非推奨」ONのときだけ「置く」を表示
            if (hasPrefabCache)
            {
                if (GUILayout.Button(T("btnDeletePrefab"), GUILayout.Height(30)))
                {
                    DeletePrefabOnly();
                }
            }
            else if (skipPrefab)
            {
                if (GUILayout.Button(T("btnPlace"), GUILayout.Height(30)))
                {
                    PlacePrefabOnly();
                }
            }

            // 解除
            bool canRemove = hasStatesCache || hasPrefabCache;
            using (new EditorGUI.DisabledScope(!canRemove))
            {
                if (GUILayout.Button(T("btnRemove"), GUILayout.Height(30)))
                {
                    if (EditorUtility.DisplayDialog("MMD Mode Settings",
                            T("dlgRemoveConfirm"), T("btnRemove"), T("btnCancel")))
                    {
                        Remove();
                    }
                }
            }
        }

        // =====================================================
        // 判定
        // =====================================================

        // 既定はアバターのBaseレイヤー。
        // アバター内に「Layer Type=Base」「Merge Animator Mode=Replace」のMA Merge Animatorがある場合は、
        // Layer Priorityが最も高いもののコントローラーを使う
        private static AnimatorController ResolveBaseController(VRCAvatarDescriptor desc, out string source)
        {
            source = "";

            var merge = desc.GetComponentsInChildren<ModularAvatarMergeAnimator>(true)
                .Where(m => m.layerType == VRCAvatarDescriptor.AnimLayerType.Base
                            && m.mergeAnimatorMode == MergeAnimatorMode.Replace
                            && m.animator is AnimatorController)
                .OrderByDescending(m => m.layerPriority)
                .FirstOrDefault();

            if (merge != null)
            {
                source = merge.gameObject.name;
                return (AnimatorController)merge.animator;
            }

            return GetBaseController(desc);
        }

        private static AnimatorController GetBaseController(VRCAvatarDescriptor desc)
        {
            var layer = desc.baseAnimationLayers.FirstOrDefault(l => l.type == VRCAvatarDescriptor.AnimLayerType.Base);
            return layer.animatorController as AnimatorController;
        }

        private static bool HasStates(AnimatorController controller)
        {
            if (controller == null) return false;
            var layers = controller.layers;
            if (layers.Length == 0 || layers[0].stateMachine == null) return false;
            return layers[0].stateMachine.states.Any(s => s.state != null
                && (s.state.name == StateOnName || s.state.name == StateOffName));
        }

        private bool HasPrefabObject()
        {
            return avatar != null && avatar.transform.Find(ObjectName) != null;
        }

        // FXレイヤーにWrite DefaultsがONのステートがあるか
        private void RefreshFx()
        {
            fxWriteDefaultsOn = false;
            if (avatar == null) return;

            try
            {
                var fx = avatar.baseAnimationLayers.FirstOrDefault(l => l.type == VRCAvatarDescriptor.AnimLayerType.FX);
                var controller = fx.animatorController as AnimatorController;
                if (controller == null) return;

                fxWriteDefaultsOn = controller.layers.Any(l => AnyWriteDefaultsOn(l.stateMachine));
            }
            catch (System.Exception e)
            {
                // 警告表示のための確認なので、失敗しても設定の邪魔はしない
                Debug.LogWarning("[MMD Mode Settings] FX check failed: " + e.Message);
            }
        }

        private static bool AnyWriteDefaultsOn(AnimatorStateMachine sm)
        {
            if (sm == null) return false;
            if (sm.states.Any(s => s.state != null && s.state.writeDefaultValues)) return true;
            return sm.stateMachines.Any(c => AnyWriteDefaultsOn(c.stateMachine));
        }

        private static GameObject FindPrefab()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab != null) return prefab;

            // 場所が違う場合は Mimoket/MMD-ModeSettings/MMD Mode.prefab で検索
            foreach (var guid in AssetDatabase.FindAssets("MMD Mode t:Prefab"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith(PrefabPathSuffix))
                    return AssetDatabase.LoadAssetAtPath<GameObject>(path);
            }
            return null;
        }

        private static AnimationClip FindEmptyClip()
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(EmptyClipPath);
            if (clip != null) return clip;

            // 場所が違う場合は Mimoket/MMD-ModeSettings/_Empty.anim で検索
            foreach (var guid in AssetDatabase.FindAssets("_Empty t:AnimationClip"))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith(EmptyClipPathSuffix))
                    return AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            }
            return null;
        }

        // =====================================================
        // 設定本体(設定済みの部分はスキップ)
        // =====================================================

        private void Apply()
        {
            if (avatar == null || baseLayer == null)
            {
                EditorUtility.DisplayDialog("MMD Mode Settings", T("dlgNeedInput"), "OK");
                return;
            }

            // 設定済みのアバターは確認してから再設定(設定済みの部分はスキップされる)
            if (HasStates(baseLayer) &&
                !EditorUtility.DisplayDialog("MMD Mode Settings", T("dlgAlready"), T("btnApply"), T("btnStop")))
            {
                return;
            }

            if (AssetDatabase.GetAssetPath(baseLayer).StartsWith("Packages/"))
            {
                EditorUtility.DisplayDialog("MMD Mode Settings", T("dlgPackages"), "OK");
                return;
            }

            if (baseLayer.layers.Length == 0)
            {
                EditorUtility.DisplayDialog("MMD Mode Settings", T("dlgNoLayer"), "OK");
                return;
            }

            var sm = baseLayer.layers[0].stateMachine;

            // ステートを新規作成する必要がある場合のみ _Empty.anim が必要
            AnimationClip emptyClip = null;
            if (FindState(sm, StateOnName) == null || FindState(sm, StateOffName) == null)
            {
                emptyClip = FindEmptyClip();
                if (emptyClip == null)
                {
                    EditorUtility.DisplayDialog("MMD Mode Settings", T("dlgClipMissing", EmptyClipPath), "OK");
                    return;
                }
            }

            // プレハブは「非推奨」OFF かつ 未配置のときのみ
            GameObject prefab = null;
            bool needPrefab = !skipPrefab && !HasPrefabObject();
            if (needPrefab)
            {
                prefab = FindPrefab();
                if (prefab == null)
                {
                    EditorUtility.DisplayDialog("MMD Mode Settings", T("dlgPrefabMissing", PrefabPath), "OK");
                    return;
                }
            }

            AddParameter(baseLayer, ParamInStation);
            AddParameter(baseLayer, ParamMMDMode);
            SetupStates(sm, emptyClip);
            if (needPrefab) PlacePrefab(prefab);

            EditorUtility.SetDirty(baseLayer);
            AssetDatabase.SaveAssets();
            needRefresh = true;
            Debug.Log(T("logApplied"));
        }

        private void PlacePrefabOnly()
        {
            if (avatar == null)
            {
                EditorUtility.DisplayDialog("MMD Mode Settings", T("dlgNeedAvatar"), "OK");
                return;
            }

            var prefab = FindPrefab();
            if (prefab == null)
            {
                EditorUtility.DisplayDialog("MMD Mode Settings", T("dlgPrefabMissing", PrefabPath), "OK");
                return;
            }
            PlacePrefab(prefab);
            needRefresh = true;
            Repaint();
        }

        private void DeletePrefabOnly()
        {
            if (avatar == null) return;
            var obj = avatar.transform.Find(ObjectName);
            if (obj != null) DestroyImmediate(obj.gameObject);
            needRefresh = true;
            Repaint();
        }

        private static void AddParameter(AnimatorController controller, string name)
        {
            if (controller.parameters.Any(p => p.name == name)) return;
            controller.AddParameter(name, AnimatorControllerParameterType.Bool);
        }

        private static AnimatorState FindState(AnimatorStateMachine sm, string name)
        {
            return sm.states.Select(s => s.state).FirstOrDefault(st => st.name == name);
        }

        // 0番目のレイヤーのステートマシンに追加する。すでにあるステート・遷移はスキップ
        private static void SetupStates(AnimatorStateMachine sm, AnimationClip emptyClip)
        {
            var on = FindState(sm, StateOnName);
            var off = FindState(sm, StateOffName);

            // 既存ノードと重ならない位置に配置
            float y = sm.states.Length > 0 ? sm.states.Max(s => s.position.y) + 120f : 120f;

            if (on == null)
            {
                on = sm.AddState(StateOnName, new Vector3(300, y));
                on.writeDefaultValues = false;
                on.motion = emptyClip;
                SetupBehaviours(on, TrackingType.Animation, true, 0f);
            }
            if (off == null)
            {
                off = sm.AddState(StateOffName, new Vector3(550, y));
                off.writeDefaultValues = false;
                off.motion = emptyClip;
                SetupBehaviours(off, TrackingType.Tracking, false, 1f);
            }

            // Any State -> On (InStation == true && MMDMode == true)
            if (!sm.anyStateTransitions.Any(t => t.destinationState == on))
            {
                var t1 = sm.AddAnyStateTransition(on);
                ApplyNoExitTimeSettings(t1);
                t1.canTransitionToSelf = false; // 再入ループ防止
                t1.AddCondition(AnimatorConditionMode.If, 0, ParamInStation);
                t1.AddCondition(AnimatorConditionMode.If, 0, ParamMMDMode);
            }

            // On -> Off (InStation == false)
            if (!on.transitions.Any(t => t.destinationState == off))
            {
                var t2 = on.AddTransition(off);
                ApplyNoExitTimeSettings(t2);
                t2.AddCondition(AnimatorConditionMode.IfNot, 0, ParamInStation);
            }

            // Off -> Exit (条件なし / Exit Time 0.1)
            if (!off.transitions.Any(t => t.isExit))
            {
                var t3 = off.AddExitTransition();
                t3.hasExitTime = true;
                t3.exitTime = 0.1f;
                t3.hasFixedDuration = true;
                t3.duration = 0f;
                t3.offset = 0f;
                t3.interruptionSource = TransitionInterruptionSource.None;
                t3.orderedInterruption = true;
            }
        }

        private static void ApplyNoExitTimeSettings(AnimatorStateTransition t)
        {
            t.hasExitTime = false;
            t.exitTime = 1f;
            t.hasFixedDuration = true;
            t.duration = 0f;
            t.offset = 0f;
            t.interruptionSource = TransitionInterruptionSource.None;
            t.orderedInterruption = true;
        }

        private static void SetupBehaviours(AnimatorState state, TrackingType tracking, bool disableLocomotion, float goalWeight)
        {
            var tc = state.AddStateMachineBehaviour<VRCAnimatorTrackingControl>();
            tc.trackingHead = tracking;
            tc.trackingLeftHand = tracking;
            tc.trackingRightHand = tracking;
            tc.trackingHip = tracking;
            tc.trackingLeftFoot = tracking;
            tc.trackingRightFoot = tracking;
            tc.trackingLeftFingers = tracking;
            tc.trackingRightFingers = tracking;
            tc.trackingEyes = tracking;
            tc.trackingMouth = tracking;

            var lc = state.AddStateMachineBehaviour<VRCAnimatorLocomotionControl>();
            lc.disableLocomotion = disableLocomotion;

            var pc = state.AddStateMachineBehaviour<VRCPlayableLayerControl>();
            pc.layer = VRC_PlayableLayerControl.BlendableLayer.FX;
            pc.goalWeight = goalWeight;
            pc.blendDuration = 0f;
        }

        // プレハブをアバター直下に配置
        private void PlacePrefab(GameObject prefab)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, avatar.transform);
            go.name = ObjectName;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            Selection.activeGameObject = go;
        }

        // =====================================================
        // 解除
        // =====================================================

        private void Remove()
        {
            if (baseLayer != null && baseLayer.layers.Length > 0)
            {
                if (AssetDatabase.GetAssetPath(baseLayer).StartsWith("Packages/"))
                {
                    EditorUtility.DisplayDialog("MMD Mode Settings", T("dlgPackages"), "OK");
                    return;
                }

                var sm = baseLayer.layers[0].stateMachine;
                var targets = sm.states
                    .Select(s => s.state)
                    .Where(st => st.name == StateOnName || st.name == StateOffName)
                    .ToArray();

                foreach (var st in targets)
                {
                    // Any State からの遷移を先に削除
                    foreach (var t in sm.anyStateTransitions.Where(t => t.destinationState == st).ToArray())
                        sm.RemoveAnyStateTransition(t);
                    sm.RemoveState(st);
                }

                // 他で使われていないパラメーターだけ削除
                RemoveParameterIfUnused(baseLayer, ParamMMDMode);
                RemoveParameterIfUnused(baseLayer, ParamInStation);

                EditorUtility.SetDirty(baseLayer);
                AssetDatabase.SaveAssets();
            }

            if (avatar != null)
            {
                var obj = avatar.transform.Find(ObjectName);
                if (obj != null) DestroyImmediate(obj.gameObject);
            }

            needRefresh = true;
            Debug.Log(T("logRemoved"));
        }

        private static void RemoveParameterIfUnused(AnimatorController controller, string name)
        {
            if (controller.layers.Any(l => IsParameterUsed(l.stateMachine, name))) return;

            var ps = controller.parameters;
            for (int i = 0; i < ps.Length; i++)
            {
                if (ps[i].name == name)
                {
                    controller.RemoveParameter(i);
                    break;
                }
            }
        }

        private static bool IsParameterUsed(AnimatorStateMachine sm, string name)
        {
            bool Uses(AnimatorStateTransition t) => t.conditions.Any(c => c.parameter == name);
            bool UsesBase(AnimatorTransition t) => t.conditions.Any(c => c.parameter == name);

            if (sm.anyStateTransitions.Any(Uses)) return true;
            if (sm.entryTransitions.Any(UsesBase)) return true;
            if (sm.states.Any(s => s.state.transitions.Any(Uses)
                                   || s.state.speedParameter == name
                                   || s.state.mirrorParameter == name
                                   || s.state.timeParameter == name
                                   || s.state.cycleOffsetParameter == name)) return true;
            foreach (var child in sm.stateMachines)
            {
                if (sm.GetStateMachineTransitions(child.stateMachine).Any(UsesBase)) return true;
                if (IsParameterUsed(child.stateMachine, name)) return true;
            }
            return false;
        }
    }
}
#endif
