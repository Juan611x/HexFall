using System;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace HexFall.UI.Tests
{
    // A live panel with the menu's own settings: without one, UI Toolkit raises no click, change or focus events.
    internal sealed class TestPanel : IDisposable
    {
        private const string SettingsPath = "Assets/_Project/UI/Themes/HexFallPanelSettings.asset";

        private readonly GameObject _host;
        private readonly PanelSettings _settings;
        private readonly RenderTexture _target;

        public TestPanel(string uxmlPath)
        {
            _target = new RenderTexture(1280, 720, 24);
            _settings = Object.Instantiate(AssetDatabase.LoadAssetAtPath<PanelSettings>(SettingsPath));
            _settings.targetTexture = _target;
            _host = new GameObject("TestPanel");
            var document = _host.AddComponent<UIDocument>();
            document.panelSettings = _settings;
            document.visualTreeAsset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(uxmlPath);
            Root = document.rootVisualElement;
        }

        public VisualElement Root { get; }

        // The object the UIDocument is on, for components that sit next to it.
        public GameObject Host => _host;

        // What Enter or a gamepad does to the focused button; it raises the same click a pointer does.
        public static void Press(VisualElement button)
        {
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
        }

        public void Dispose()
        {
            Object.DestroyImmediate(_host);
            Object.DestroyImmediate(_settings);
            _target.Release();
            Object.DestroyImmediate(_target);
        }
    }
}
