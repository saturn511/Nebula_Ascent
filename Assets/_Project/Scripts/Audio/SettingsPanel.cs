using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace SpaceAdventure
{
    /// <summary>
    /// Reusable settings overlay with Master / Music / SFX sliders and a mute toggle.
    /// Built entirely in code with the same UIFactory widgets as the rest of the UI, and used by
    /// both the main menu and the in-game pause screen (there is only one settings screen).
    /// </summary>
    public class SettingsPanel : MonoBehaviour
    {
        private static readonly List<SettingsPanel> OpenPanels = new List<SettingsPanel>();

        private GameObject panel;
        private Slider masterSlider;
        private Slider musicSlider;
        private Slider sfxSlider;
        private Text masterValue;
        private Text musicValue;
        private Text sfxValue;
        private Button muteButton;

        public bool IsOpen { get { return panel != null && panel.activeSelf; } }
        public static bool AnyOpen
        {
            get
            {
                for (int i = OpenPanels.Count - 1; i >= 0; i--)
                {
                    if (OpenPanels[i] == null) OpenPanels.RemoveAt(i);
                    else if (OpenPanels[i].IsOpen) return true;
                }
                return false;
            }
        }

        public static void CloseTop()
        {
            for (int i = OpenPanels.Count - 1; i >= 0; i--)
            {
                SettingsPanel panel = OpenPanels[i];
                if (panel == null) { OpenPanels.RemoveAt(i); continue; }
                if (!panel.IsOpen) continue;
                panel.Show(false);
                return;
            }
        }

        public static SettingsPanel Create(Transform canvas)
        {
            RectTransform root = UIFactory.CreateRect(canvas, "SettingsOverlay");
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            SettingsPanel settings = root.gameObject.AddComponent<SettingsPanel>();
            settings.Build(root);
            settings.Show(false);
            return settings;
        }

        private void Build(RectTransform root)
        {
            panel = root.gameObject;
            UIFactory.CreateFullScreen(root, "Dim", new Color(0.02f, 0.03f, 0.08f, 0.9f), true);

            UIFactory.CreateText(root, "Title", "SETTINGS", 68, UIFactory.TitleColor,
                new Vector2(0, 110), new Vector2(900, 90), TextAnchor.MiddleCenter, FontStyle.Bold);
            UIFactory.CreateText(root, "Subtitle", "Audio levels are saved automatically", 26, UIFactory.DimColor,
                new Vector2(0, 196), new Vector2(900, 40));

            masterSlider = BuildRow(root, "Master", "MASTER", 270, AudioManager.MasterVolume, out masterValue);
            musicSlider = BuildRow(root, "Music", "MUSIC", 370, AudioManager.MusicVolume, out musicValue);
            sfxSlider = BuildRow(root, "Sfx", "SFX", 470, AudioManager.SfxVolume, out sfxValue);

            masterSlider.onValueChanged.AddListener(OnMasterChanged);
            musicSlider.onValueChanged.AddListener(OnMusicChanged);
            sfxSlider.onValueChanged.AddListener(OnSfxChanged);

            muteButton = UIFactory.CreateButton(root, "MuteButton", "SOUND: ON", new Vector2(0, 590), new Vector2(440, 74),
                OnMuteClicked, UIFactory.ButtonAccent, 30);

            UIFactory.CreateButton(root, "SettingsBackButton", "Back", new Vector2(0, 700), new Vector2(360, 70),
                () => Show(false), UIFactory.ButtonQuiet, 30);

            UIFactory.CreateText(root, "Hint", "Tip: lower Music if you want the jetpack and impacts louder.", 22,
                UIFactory.DimColor, new Vector2(0, 790), new Vector2(1100, 34));
        }

        private static Slider BuildRow(Transform root, string name, string label, float y, float value, out Text valueText)
        {
            UIFactory.CreateText(root, name + "Label", label, 30, UIFactory.TextColor,
                new Vector2(-430, y), new Vector2(280, 50), TextAnchor.MiddleRight, FontStyle.Bold);

            Slider slider = UIFactory.CreateSlider(root, name + "Slider", new Vector2(70, y), new Vector2(660, 44),
                0f, 1f, value);

            valueText = UIFactory.CreateText(root, name + "Value", Percent(value), 28, UIFactory.GoldColor,
                new Vector2(510, y), new Vector2(140, 44), TextAnchor.MiddleLeft, FontStyle.Bold);
            return slider;
        }

        public void Show(bool show)
        {
            if (panel == null) return;
            if (show)
            {
                SyncFromAudio();
                panel.SetActive(true);
                panel.transform.SetAsLastSibling();
                if (!OpenPanels.Contains(this)) OpenPanels.Add(this);
            }
            else
            {
                panel.SetActive(false);
                OpenPanels.Remove(this);
            }
        }

        private void OnDestroy()
        {
            OpenPanels.Remove(this);
        }

        private void SyncFromAudio()
        {
            masterSlider.SetValueWithoutNotify(AudioManager.MasterVolume);
            musicSlider.SetValueWithoutNotify(AudioManager.MusicVolume);
            sfxSlider.SetValueWithoutNotify(AudioManager.SfxVolume);
            masterValue.text = Percent(AudioManager.MasterVolume);
            musicValue.text = Percent(AudioManager.MusicVolume);
            sfxValue.text = Percent(AudioManager.SfxVolume);
            UIFactory.SetLabel(muteButton, AudioManager.Muted ? "SOUND: MUTED" : "SOUND: ON");
        }

        private void OnMasterChanged(float value)
        {
            AudioManager.SetMasterVolume(value);
            masterValue.text = Percent(value);
        }

        private void OnMusicChanged(float value)
        {
            AudioManager.SetMusicVolume(value);
            musicValue.text = Percent(value);
        }

        private void OnSfxChanged(float value)
        {
            AudioManager.SetSfxVolume(value);
            sfxValue.text = Percent(value);
        }

        private void OnMuteClicked()
        {
            AudioManager.ToggleMuted();
            SyncFromAudio();
        }

        private static string Percent(float value)
        {
            return Mathf.RoundToInt(Mathf.Clamp01(value) * 100f) + "%";
        }
    }
}
