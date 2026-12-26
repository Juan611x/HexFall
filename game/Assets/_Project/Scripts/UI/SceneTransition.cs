using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace HexFall.UI
{
    // The one way between the menu and the game scenes: it covers the screen, loads behind it and reveals the new
    // scene once it is ready. The menu scene carries it and it outlives every scene; a game scene started directly
    // in the Editor has none, and there the next scene just loads.
    [RequireComponent(typeof(UIDocument))]
    public sealed class SceneTransition : MonoBehaviour
    {
        // A scene that never says it is ready is shown anyway after this long.
        private const float ReadyLimitSeconds = 10f;
        // Ticks fully covered before the load starts: the old scene must be off the screen when a frame freezes.
        private const int CoveredTicks = 2;

        private static SceneTransition _current;

        // Replaced by tests, which must not leave the test scene.
        internal static Action<string> LoadDirect = SceneManager.LoadScene;

        // Starts loading a scene and returns how to ask for its progress; 1 is loaded and active.
        internal Func<string, Func<float>> StartLoad = StartSceneLoad;
        internal Func<int, int> PickTip = count => UnityEngine.Random.Range(0, count);

        private readonly SceneTransitionTimeline _timeline = new SceneTransitionTimeline();
        private readonly List<Func<bool>> _waits = new List<Func<bool>>();
        private LoadingScreenView _view;
        private string _next;
        private Func<float> _progress;
        private int _coveredTicks;
        private float _waited;
        private float _waitLimit;
        private bool _following;
        private bool _holdsInput;

        public static bool IsBusy => _current != null && _current._timeline.Phase != TransitionPhase.Idle;

        // The player's input is held from the request until the new scene starts to show.
        public static bool HoldsInput => _current != null && _current._holdsInput;

        // Fades the screen in over the scene that is leaving.
        public static void Load(string scene) => Go(scene, false);

        // Covers at once, for a scene that is already falling apart (a match whose connection is gone).
        public static void Cut(string scene) => Go(scene, true);

        // For a scene that has more to do after it loaded: it stays covered until `ready` answers true. Call it while
        // the scene loads (Awake or OnEnable); at any other time there is nothing to hold.
        public static void WaitFor(Func<bool> ready)
        {
            if (_current != null && _current._progress != null) _current._waits.Add(ready);
        }

        // For a load someone else started (Netcode's arena): covers at once and follows it. Once loaded it says it
        // waits for the others until `ready`, or until the limit. The next scene asked for still takes over.
        public static void Follow(string scene, Func<float> progress, Func<bool> ready, float limitSeconds)
        {
            if (_current != null) _current.BeginFollowing(scene, progress, ready, limitSeconds);
        }

        private static void Go(string scene, bool cut)
        {
            if (_current == null) LoadDirect(scene);
            else _current.Begin(scene, cut);
        }

        private void OnEnable()
        {
            if (Build())
            {
                DontDestroyOnLoad(gameObject);
                return;
            }

            // The menu scene was loaded again and the first one is still here.
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void OnDisable() => TearDown();

        private void Update() => Tick(Time.unscaledDeltaTime);

        // False when another one is already in charge.
        internal bool Build()
        {
            if (_current != null) return _current == this;
            _view = new LoadingScreenView(GetComponent<UIDocument>().rootVisualElement);
            _current = this;
            return true;
        }

        internal void TearDown()
        {
            if (_current != this) return;
            ReleaseInput();
            _current = null;
        }

        internal void Tick(float deltaSeconds)
        {
            if (_timeline.Phase == TransitionPhase.Idle) return;
            // A menu left open in the old scene opens the gate when it goes away.
            if (_holdsInput) LocalInputGate.SetBlocked(true);

            var loaded = 0f;
            var ready = false;
            var onOthers = false;
            if (_timeline.Phase == TransitionPhase.Loading)
            {
                loaded = Advance();
                var settled = _next == null && loaded >= 1f;
                ready = settled && IsReady(deltaSeconds);
                onOthers = settled && !ready && _following;
            }

            if (onOthers) _view.WaitForOthers(_waited);
            _timeline.Tick(deltaSeconds, loaded, ready, onOthers);
            if (_timeline.Phase == TransitionPhase.Revealing) ReleaseInput();
            Draw();
        }

        private void Begin(string scene, bool cut)
        {
            _next = scene;
            Announce(scene);

            // A load cannot be stopped: the new one follows it, still covered.
            if (_timeline.Phase != TransitionPhase.Loading)
            {
                _progress = null;
                _coveredTicks = 0;
                _timeline.Begin(cut);
            }

            Draw();
        }

        private void BeginFollowing(string scene, Func<float> progress, Func<bool> ready, float limitSeconds)
        {
            _next = null;
            Announce(scene);
            Attend(progress, limitSeconds, true);
            _waits.Add(ready);
            _timeline.Begin(true);
            Draw();
        }

        private void Announce(string scene)
        {
            _view.Describe(LoadingText.For(scene), LoadingText.Tips[PickTip(LoadingText.Tips.Length)]);
            _holdsInput = true;
            LocalInputGate.SetBlocked(true);
        }

        // Takes a load as the current one; nothing asked of the one before counts.
        private void Attend(Func<float> progress, float limitSeconds, bool following)
        {
            _progress = progress;
            _waits.Clear();
            _waited = 0f;
            _waitLimit = limitSeconds;
            _following = following;
        }

        // Starts the load that is due and returns how far the current one is.
        private float Advance()
        {
            if (_progress != null && _progress() < 1f) return _progress();
            if (_next == null) return _progress != null ? 1f : 0f;
            if (++_coveredTicks < CoveredTicks) return 0f;

            var scene = _next;
            _next = null;
            // Only after a load that another one follows; the circle starts over with it.
            if (_progress != null) _timeline.Begin(true);
            Attend(StartLoad(scene), ReadyLimitSeconds, false);
            return _progress();
        }

        private bool IsReady(float deltaSeconds)
        {
            var pending = _waits.Exists(wait => !wait());
            if (!pending) return true;
            _waited += Mathf.Min(deltaSeconds, SceneTransitionTimeline.LongestStep);
            return _waited >= _waitLimit;
        }

        private void ReleaseInput()
        {
            if (!_holdsInput) return;
            _holdsInput = false;
            _progress = null;
            _waits.Clear();
            LocalInputGate.SetBlocked(false);
        }

        private void Draw() => _view.Draw(_timeline.Phase != TransitionPhase.Idle, _timeline.Opacity, _timeline.Progress);

        private static Func<float> StartSceneLoad(string scene)
        {
            var operation = SceneManager.LoadSceneAsync(scene);
            return () => ProgressOf(operation);
        }

        // 1 only once the scene is active. No operation (a scene that is not in the build, which Unity logs) counts as
        // loaded, so the player is not left behind the screen.
        public static float ProgressOf(AsyncOperation operation) =>
            operation == null || operation.isDone ? 1f : Mathf.Min(operation.progress, 0.99f);

        // Runs on every play session, because statics survive it when domain reload is disabled.
        // Not named Reset: Unity calls that one on the component when it is added.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        internal static void ResetStatics()
        {
            _current = null;
            LoadDirect = SceneManager.LoadScene;
        }
    }
}
