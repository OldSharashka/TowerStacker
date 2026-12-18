using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Tower.Unity.View
{
    internal sealed class GameMenuView
    {
        private static readonly Vector2 Center = new(.5f, .5f);
        private static readonly Vector2 TopCenter = new(.5f, 1f);
        private static readonly Vector2 BottomCenter = new(.5f, 0f);
        private static readonly Color PanelColor = new(.035f, .062f, .13f, .96f);
        private static readonly Color Secondary = new(.115f, .175f, .28f, 1f);
        private static readonly Color Ink = new(.92f, .96f, 1f);
        private static readonly Color Muted = new(.63f, .72f, .84f);
        private static readonly Color Gold = new(1f, .78f, .39f);
        private static readonly Color DarkInk = new(.13f, .10f, .075f);

        private readonly RectTransform titleScreen;
        private readonly RectTransform settingsScreen;
        private readonly Button startButton;
        private readonly Button settingsButton;
        private readonly Button resumeButton;
        private readonly Button returnButton;
        private GameObject previousSelection;

        public GameMenuView(Transform uiRoot, UnityAction start, UnityAction openSettings,
            UnityAction closeSettings, UnityAction quit, UnityAction returnToResult, TowerAudio audio, PlanetArtPresentation art)
        {
            RectTransform root = CreateLayer(uiRoot, "Game Menu");

            titleScreen = CreateLayer(root, "Start Screen");
            UiFactory.CreateImage(titleScreen, "Backdrop", new Color(.012f, .023f, .07f, .26f), true)
                .gameObject.AddComponent<TitleBackdrop>();

            var title = Place(titleScreen, "Title", TopCenter, new Vector2(0, -116), new Vector2(900, 108));
            var titleText = AddLabel(title, "高塔堆叠者", 74, Ink);
            titleText.fontStyle = FontStyle.Bold;
            var shadow = titleText.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(.01f, .023f, .06f, .92f);
            shadow.effectDistance = new Vector2(0f, -4f);

            var actions = Place(titleScreen, "Actions", BottomCenter, new Vector2(0, 108), new Vector2(596, 116));
            AddPanel(actions);
            startButton = MakeButton(actions, "Start Game", "开始游戏", Center, new Vector2(-112, 0),
                new Vector2(304, 68), Gold, DarkInk, start);
            MakeButton(actions, "Quit Game", "退出游戏", Center, new Vector2(156, 0),
                new Vector2(188, 68), Secondary, Ink, quit);

            var topRight = Vector2.one;
            settingsButton = MakeButton(root, "Settings Button", "设置", topRight, new Vector2(-84, -49),
                new Vector2(120, 50), UiFactory.Navy, UiFactory.Paper, openSettings);

            returnButton = MakeButton(root, "Return to Result", "返回结算", topRight, new Vector2(-106, -49),
                new Vector2(164, 50), UiFactory.Navy, UiFactory.Paper, returnToResult);
            returnButton.gameObject.SetActive(false);

            settingsScreen = CreateLayer(root, "Settings Screen");
            UiFactory.CreateImage(settingsScreen, "Backdrop", new Color(.012f, .023f, .07f, .70f), true);
            var panel = Place(settingsScreen, "Panel", Center, Vector2.zero, new Vector2(620, art ? 520 : 400));
            AddPanel(panel);
            AddLabel(Place(panel, "Title", TopCenter, new Vector2(0, -52), new Vector2(500, 60)), "设置", 42, Ink)
                .fontStyle = FontStyle.Bold;
            MakeVolumeSlider(panel, "Music", "音乐音量", art ? 136 : 64, audio ? audio.MusicVolume : 1f,
                audio ? audio.SetMusicVolume : null);
            MakeVolumeSlider(panel, "Sound", "音效音量", art ? 74 : -2, audio ? audio.EffectsVolume : 1f,
                audio ? audio.SetEffectsVolume : null);

            if (art)
            {
                MakeChoice(panel, "Harbor Motion", "环境动态", 1, "开启", "关闭",
                    art.HarborMotion, art.SetHarborMotion);
                MakeChoice(panel, "Lighting", "光照模式", -76, "昼夜", "固定",
                    !art.FixedLight, cycle => art.SetFixedLight(!cycle));
            }

            resumeButton = MakeButton(panel, "Resume Game", "继续游戏", BottomCenter, new Vector2(-141, 62),
                new Vector2(270, 60), Gold, DarkInk, closeSettings);
            MakeButton(panel, "Quit Game", "退出游戏", BottomCenter, new Vector2(141, 62),
                new Vector2(270, 60), Secondary, Ink, quit);

            settingsScreen.gameObject.SetActive(false);
            settingsButton.gameObject.SetActive(false);
            titleScreen.gameObject.SetActive(false);
        }

        public void ShowTitle()
        {
            titleScreen.gameObject.SetActive(true);
            Select(startButton.gameObject);
        }

        public void ShowGame()
        {
            if (titleScreen.gameObject.activeSelf) Select(null);
            titleScreen.gameObject.SetActive(false);
            ShowPlanetView(false);
        }

        public void ShowPlanetView(bool viewing)
        {
            settingsButton.gameObject.SetActive(!viewing);
            returnButton.gameObject.SetActive(viewing);
        }

        public bool IsOverReturnButton(Vector2 mouse) =>
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)returnButton.transform, mouse);

        public void ShowSettings(bool visible)
        {
            if (visible)
            {
                previousSelection = EventSystem.current ? EventSystem.current.currentSelectedGameObject : null;
                settingsButton.gameObject.SetActive(false);
                settingsScreen.gameObject.SetActive(true);
                Select(resumeButton.gameObject);
            }
            else
            {
                settingsScreen.gameObject.SetActive(false);
                settingsButton.gameObject.SetActive(true);
                Select(previousSelection && previousSelection.activeInHierarchy
                    ? previousSelection : settingsButton.gameObject);
                previousSelection = null;
            }
        }

        public bool IsOverSettingsButton(Vector2 mouse) =>
            settingsButton.gameObject.activeInHierarchy &&
            RectTransformUtility.RectangleContainsScreenPoint((RectTransform)settingsButton.transform, mouse);

        private static void MakeChoice(Transform parent, string name, string title, float y,
            string first, string second, bool selected, UnityAction<bool> changed)
        {
            var row = Place(parent, name, Center, new Vector2(0, y), new Vector2(520, 58));
            AddLabel(Place(row, "Label", Center, new Vector2(-175, 0), new Vector2(170, 44)),
                title, 24, Ink).alignment = TextAnchor.MiddleLeft;
            var size = new Vector2(150, 50);
            Button left = null, right = null;
            left = MakeButton(row, "First", first, Center, new Vector2(22, 0), size,
                Secondary, Ink, () => Choose(true));
            right = MakeButton(row, "Second", second, Center, new Vector2(185, 0), size,
                Secondary, Ink, () => Choose(false));
            Paint(left, selected);
            Paint(right, !selected);

            void Choose(bool value)
            {
                if (selected == value) return;
                selected = value;
                Paint(left, value);
                Paint(right, !value);
                changed(value);
            }

            void Paint(Button button, bool active)
            {
                var text = button.GetComponentInChildren<Text>();
                text.fontSize = 23;
                text.color = active ? DarkInk : Ink;
                var colors = button.colors;
                var fill = active ? Gold : Secondary;
                colors.normalColor = fill;
                colors.selectedColor = colors.highlightedColor = Color.Lerp(fill, Color.white, .14f);
                colors.pressedColor = Color.Lerp(fill, Color.black, .16f);
                button.colors = colors;
            }
        }

        private static void MakeVolumeSlider(Transform parent, string name, string label, float y,
            float initialValue, UnityAction<float> onChanged)
        {
            var row = Place(parent, name, Center, new Vector2(0, y), new Vector2(520, 54));
            var title = Place(row, "Label", new Vector2(0, .5f), new Vector2(68, 0), new Vector2(136, 44));
            AddLabel(title, label, 24, Ink).alignment = TextAnchor.MiddleLeft;
            var value = AddLabel(Place(row, "Value", new Vector2(1, .5f), new Vector2(-28, 0),
                new Vector2(60, 38)), string.Empty, 21, Muted);

            var root = Place(row, "Slider", new Vector2(1, .5f), new Vector2(-192, 0), new Vector2(250, 36));
            UiFactory.CreateImage(root, "Clickable Area", Color.clear, true);
            var track = Place(root, "Track", Center, Vector2.zero, new Vector2(234, 9));
            UiFactory.CreateImage(track, "Track Background", new Color(.18f, .26f, .39f));
            var fill = UiFactory.CreateImage(track, "Fill", new Color(.36f, .73f, .88f));
            var handleArea = Place(root, "Handle Area", Center, Vector2.zero, new Vector2(234, 30));
            var handle = Place(handleArea, "Handle", Center, Vector2.zero, new Vector2(19, 25));
            var handleImage = UiFactory.CreateImage(handle, "Marker", Ink);

            var slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle;
            slider.targetGraphic = handleImage;
            slider.interactable = onChanged != null;
            slider.SetValueWithoutNotify(initialValue);
            value.text = $"{Mathf.RoundToInt(initialValue * 100f)}%";
            slider.onValueChanged.AddListener(volume =>
            {
                value.text = $"{Mathf.RoundToInt(volume * 100f)}%";
                onChanged?.Invoke(volume);
            });
        }

        private static void AddPanel(RectTransform panel)
        {
            var image = UiFactory.CreateImage(panel, "Panel Background", PanelColor, true);
            var outline = image.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(.36f, .69f, .92f, .44f);
            outline.effectDistance = new Vector2(1f, -1f);
        }

        private static Button MakeButton(Transform parent, string name, string label, Vector2 anchor,
            Vector2 position, Vector2 size, Color fill, Color textColor, UnityAction action)
        {
            var rect = Place(parent, name, anchor, position, size);
            var image = UiFactory.Rounded(rect, "Background", Color.white);
            image.raycastTarget = true;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.normalColor = fill;
            colors.highlightedColor = Color.Lerp(fill, Color.white, .16f);
            colors.pressedColor = Color.Lerp(fill, Color.black, .22f);
            colors.selectedColor = Color.Lerp(fill, Color.white, .10f);
            button.colors = colors;
            button.onClick.AddListener(action);
            AddLabel(rect, label, name == "Settings Button" || name == "Return to Result" ? UiFactory.ButtonSize : 27, textColor).fontStyle = FontStyle.Bold;
            return button;
        }

        private static Text AddLabel(RectTransform parent, string text, int size, Color color)
        {
            var label = UiFactory.CreateLabel(parent, "Text", text, size, color,
                TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = Vector2.zero;
            label.rectTransform.offsetMax = Vector2.zero;
            return label;
        }

        private static RectTransform Place(Transform parent, string name, Vector2 anchor,
            Vector2 position, Vector2 size) =>
            UiFactory.CreateRect(parent, name, anchor, anchor, Center, position, size);

        private static RectTransform CreateLayer(Transform parent, string name) =>
            UiFactory.CreateRect(parent, name, Vector2.zero, Vector2.one, Center, Vector2.zero, Vector2.zero);

        private static void Select(GameObject item)
        {
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(item);
        }
    }
}
