using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Hidden Live playback controls. Double-tap the screen to show replay, exit
/// and a draggable seek bar. The overlay is runtime-only and never appears in
/// the normal Live HUD.
/// </summary>
public sealed class LivePlaybackOverlay : MonoBehaviour
{
    private const float DoubleTapWindow = 0.36f;
    private const float DoubleTapDistance = 110f;

    private GameObject overlay;
    private Slider progress;
    private Text timeText;
    private Text pauseLabel;
    private float lastTapTime = -10f;
    private Vector2 lastTapPosition;
    private bool updatingSlider;

    private void Awake()
    {
        CreateUi();
    }

    private void OnDestroy()
    {
        if (overlay != null)
            Destroy(overlay);
    }

    private void Update()
    {
        Gallop.Live.Director director = Gallop.Live.Director.instance;
        if (director == null || !director._isLiveSetup)
        {
            SetVisible(false);
            return;
        }

        DetectDoubleTap();
        if (overlay != null && overlay.activeSelf)
        {
            if (pauseLabel != null)
                pauseLabel.text = director.IsPlaybackPaused ? "继续" : "暂停";
            RefreshProgress(director);
        }
    }

    private void DetectDoubleTap()
    {
        if (Input.touchCount == 1)
        {
            Touch touch = Input.GetTouch(0);
            if (touch.phase != TouchPhase.Ended || touch.deltaPosition.sqrMagnitude > 400f)
                return;
            if (overlay != null && overlay.activeSelf && EventSystem.current != null &&
                EventSystem.current.IsPointerOverGameObject(touch.fingerId))
                return;
            RegisterTap(touch.position);
            return;
        }

#if UNITY_EDITOR || UNITY_STANDALONE
        if (Input.GetMouseButtonDown(0))
        {
            if (overlay != null && overlay.activeSelf && EventSystem.current != null &&
                EventSystem.current.IsPointerOverGameObject())
                return;
            RegisterTap(Input.mousePosition);
        }
#endif
    }

    private void RegisterTap(Vector2 position)
    {
        float now = Time.unscaledTime;
        if (now - lastTapTime <= DoubleTapWindow &&
            Vector2.Distance(position, lastTapPosition) <= DoubleTapDistance)
        {
            lastTapTime = -10f;
            SetVisible(overlay == null || !overlay.activeSelf);
            AfcLog.Mark("[Playback] overlay toggled visible=" + (overlay != null && overlay.activeSelf));
            return;
        }
        lastTapTime = now;
        lastTapPosition = position;
    }

    private void CreateUi()
    {
        Canvas canvas = GetComponentInParent<Canvas>();
        Transform parent = canvas != null ? canvas.transform : transform.root;
        if (parent == null)
            return;

        overlay = new GameObject("LivePlaybackOverlay", typeof(RectTransform), typeof(Image), typeof(Canvas), typeof(GraphicRaycaster));
        overlay.transform.SetParent(parent, false);
        overlay.layer = gameObject.layer;
        Canvas overlayCanvas = overlay.GetComponent<Canvas>();
        overlayCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        overlayCanvas.overrideSorting = true;
        overlayCanvas.sortingOrder = 32000;
        RectTransform root = (RectTransform)overlay.transform;
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        Image shade = overlay.GetComponent<Image>();
        // The overlay must not dim the live image. The transparent image only
        // provides a raycast surface while the controls are visible.
        shade.color = Color.clear;
        shade.raycastTarget = true;

        GameObject panelObject = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        panelObject.transform.SetParent(overlay.transform, false);
        panelObject.layer = gameObject.layer;
        RectTransform panel = (RectTransform)panelObject.transform;
        panel.anchorMin = new Vector2(0.5f, 0f);
        panel.anchorMax = new Vector2(0.5f, 0f);
        panel.pivot = new Vector2(0.5f, 0f);
        panel.anchoredPosition = new Vector2(0f, 34f);
        panel.sizeDelta = new Vector2(760f, 190f);
        panelObject.GetComponent<Image>().color = new Color(0.025f, 0.035f, 0.025f, 0.94f);

        Text title = CreateText(panel, "Title", "Live 控制", 20, TextAnchor.MiddleLeft);
        RectTransform titleRect = title.rectTransform;
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.offsetMin = new Vector2(18f, -34f);
        titleRect.offsetMax = new Vector2(-18f, -4f);

        progress = SliderControl.CreateProgressBar(panel);
        RectTransform progressRect = (RectTransform)progress.transform;
        progressRect.anchorMin = new Vector2(0f, 0.34f);
        progressRect.anchorMax = new Vector2(1f, 0.62f);
        progressRect.offsetMin = new Vector2(18f, 0f);
        progressRect.offsetMax = new Vector2(-18f, 0f);
        // The native prefab's visual track is thin; make the actual pointer
        // hit area tall enough for a comfortable iPad drag.
        Image sliderHit = progress.GetComponent<Image>();
        if (sliderHit == null) sliderHit = progress.gameObject.AddComponent<Image>();
        sliderHit.color = Color.clear;
        sliderHit.raycastTarget = true;
        if (progress.handleRect != null)
            progress.handleRect.sizeDelta = new Vector2(36f, 36f);
        progress.onValueChanged.AddListener(OnProgressChanged);

        timeText = CreateText(panel, "Time", "0.0s / 0.0s", 16, TextAnchor.MiddleRight);
        RectTransform timeRect = timeText.rectTransform;
        timeRect.anchorMin = new Vector2(0f, 0.55f);
        timeRect.anchorMax = new Vector2(1f, 0.75f);
        timeRect.offsetMin = new Vector2(18f, 0f);
        timeRect.offsetMax = new Vector2(-18f, 0f);

        Button pause = CreateButton(panel, "Pause", "暂停", new Vector2(55f, 16f), new Vector2(160f, 42f), TogglePause);
        pauseLabel = pause.GetComponentInChildren<Text>();
        CreateButton(panel, "Replay", "重播", new Vector2(300f, 16f), new Vector2(160f, 42f), Replay);
        CreateButton(panel, "Exit", "退出", new Vector2(600f, 16f), new Vector2(120f, 42f), Exit);

        overlay.SetActive(false);
    }

    private static Text CreateText(RectTransform parent, string name, string value, int size, TextAnchor alignment)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        Text text = go.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.text = value;
        text.fontSize = size;
        text.color = new Color(0.86f, 1f, 0.86f, 1f);
        text.alignment = alignment;
        text.raycastTarget = false;
        return text;
    }

    private static Button CreateButton(RectTransform parent, string name, string label,
        Vector2 position, Vector2 size, UnityEngine.Events.UnityAction onClick)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(0f, 0f);
        rect.pivot = new Vector2(0f, 0f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        Image image = go.GetComponent<Image>();
        image.color = name == "Exit"
            ? new Color(0.48f, 0.18f, 0.18f, 1f)
            : new Color(0.18f, 0.40f, 0.22f, 1f);
        Button button = go.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(onClick);

        Text text = CreateText(rect, "Label", label, 18, TextAnchor.MiddleCenter);
        RectTransform textRect = text.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(4f, 2f);
        textRect.offsetMax = new Vector2(-4f, -2f);
        return button;
    }

    private void OnProgressChanged(float value)
    {
        if (updatingSlider)
            return;
        Gallop.Live.Director director = Gallop.Live.Director.instance;
        if (director == null || !director._isLiveSetup || director.totalTime <= 0f)
            return;
        director.SeekPlayback(value * director.totalTime);
    }

    private void RefreshProgress(Gallop.Live.Director director)
    {
        float total = Mathf.Max(0f, director.totalTime);
        SliderControl control = progress == null ? null : progress.GetComponent<SliderControl>();
        if (control != null && control.IsDragging)
            return;
        updatingSlider = true;
        progress.SetValueWithoutNotify(total > 0f ? Mathf.Clamp01(director._liveCurrentTime / total) : 0f);
        timeText.text = string.Format(System.Globalization.CultureInfo.InvariantCulture,
            "{0:F1}s / {1:F1}s", Mathf.Clamp(director._liveCurrentTime, 0f, total), total);
        updatingSlider = false;
    }

    private void TogglePause()
    {
        Gallop.Live.Director director = Gallop.Live.Director.instance;
        if (director == null || !director._isLiveSetup)
            return;
        director.sliderControl?.TogglePause();
        if (pauseLabel != null)
            pauseLabel.text = director.IsPlaybackPaused ? "继续" : "暂停";
    }

    private void Replay()
    {
        Gallop.Live.Director.instance?.RestartPlayback();
        SetVisible(false);
    }

    private void Exit()
    {
        Gallop.Live.Director.instance?.RequestExitLive();
        SetVisible(false);
    }

    private void Hide()
    {
        SetVisible(false);
    }

    private void SetVisible(bool visible)
    {
        if (overlay != null && overlay.activeSelf != visible)
            overlay.SetActive(visible);
    }
}
