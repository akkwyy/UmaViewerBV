using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Live 选择面板上方的独立音轨替换层。
/// 此行不往原生 Live Character Select 控件层级里塞内容，而是在同一 Canvas
/// 下创建黑色半透明覆盖层；按缺少音轨的角色保存映射，确认后才应用。
/// </summary>
public partial class UmaViewerUI
{
    private const int VocalTrackColumns = 6;
    private const float VocalTrackButtonWidth = 166f;
    private const float VocalTrackButtonHeight = 46f;
    private const float VocalTrackCellHeight = 52f;
    private static Sprite _roundedSprite;
    private const float VocalVolumeStep = 0.05f;

    [Header("Live 选择面板 · 槽位快捷操作栏")]
    [SerializeField] private float liveAudioBarBottom = 88f;
    [SerializeField] private float liveAudioBarWidth = 720f;

    private RectTransform _liveAudioBar;
    private RectTransform _liveVocalOverlay;
    private RectTransform _vocalTrackContent;
    private TextMeshProUGUI _vocalTrackPrompt;
    private readonly List<int> _vocalSingerIds = new List<int>();
    private readonly List<int> _vocalMissingCharaIds = new List<int>();
    private readonly Dictionary<int, int> _liveVocalTrackMap = new Dictionary<int, int>();
    private readonly Dictionary<int, int> _pendingVocalTrackMap = new Dictionary<int, int>();
    private readonly Dictionary<int, Dictionary<int, TextMeshProUGUI>> _vocalTrackLabels =
        new Dictionary<int, Dictionary<int, TextMeshProUGUI>>();
    private int _vocalSingerSongId = -1;
    private int _vocalSingerCountSongId = -1;
    private int _vocalSingerCount;
    private string _vocalTrackUiSignature = string.Empty;
    private bool _resumePlayAfterVocalConfirm;

    private RectTransform GetOrCreateLiveAudioBar()
    {
        if (_liveAudioBar != null)
            return _liveAudioBar;
        if (LiveSelectInfoText == null)
            return null;

        RectTransform info = LiveSelectInfoText.transform as RectTransform;
        if (info == null)
            return null;

        RectTransform panel = info.parent as RectTransform;
        if (panel == null)
            panel = info;

        GameObject go = new GameObject("LiveSlotActionBar", typeof(RectTransform));
        go.transform.SetParent(panel, false);
        go.transform.SetAsLastSibling();

        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0.5f, 0f);
        rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, liveAudioBarBottom);
        rect.sizeDelta = new Vector2(liveAudioBarWidth, 46f);
        _liveAudioBar = rect;
        return rect;
    }

    private RectTransform GetOrCreateLiveVocalOverlay()
    {
        if (_liveVocalOverlay != null)
            return _liveVocalOverlay;
        if (LiveSelectPannel == null || LiveSelectInfoText == null)
            return null;

        Transform parent = LiveSelectPannel.transform.parent;
        if (parent == null)
            parent = LiveSelectInfoText.transform.root;
        if (parent == null)
            return null;

        // Full-screen transparent root for input blocking. The visible panel is
        // a centered child using the iPad 10th-generation display aspect ratio.
        GameObject go = new GameObject("LiveVocalOverlay", typeof(RectTransform), typeof(Image), typeof(Canvas), typeof(GraphicRaycaster));
        go.transform.SetParent(parent, false);
        go.transform.SetAsLastSibling();
        go.layer = LiveSelectPannel.layer;
        Canvas rootCanvas = go.GetComponent<Canvas>();
        rootCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        rootCanvas.overrideSorting = true;
        rootCanvas.sortingOrder = 31000;

        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Image scrim = go.GetComponent<Image>();
        scrim.color = new Color(0f, 0f, 0f, 0.18f);
        scrim.raycastTarget = true;

        GameObject panelGo = new GameObject("VocalSelectionPanel", typeof(RectTransform), typeof(Image), typeof(AspectRatioFitter));
        panelGo.transform.SetParent(go.transform, false);
        panelGo.layer = go.layer;
        RectTransform panel = (RectTransform)panelGo.transform;
        panel.anchorMin = new Vector2(0.5f, 0.5f);
        panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = Vector2.zero;
        // Six 166px buttons + five 8px gaps + a small outer margin.
        panel.sizeDelta = new Vector2(1100f, 0f);
        Image panelImage = panelGo.GetComponent<Image>();
        panelImage.color = new Color(0.16f, 0.23f, 0.17f, 0.80f);
        ApplyRounded(panelImage);
        AspectRatioFitter aspect = panelGo.GetComponent<AspectRatioFitter>();
        aspect.aspectMode = AspectRatioFitter.AspectMode.WidthControlsHeight;
        aspect.aspectRatio = 2360f / 1640f;

        GameObject promptGo = new GameObject("Prompt", typeof(RectTransform), typeof(TextMeshProUGUI));
        promptGo.transform.SetParent(panel, false);
        promptGo.layer = go.layer;
        RectTransform promptRect = (RectTransform)promptGo.transform;
        promptRect.anchorMin = new Vector2(0f, 1f);
        promptRect.anchorMax = new Vector2(1f, 1f);
        promptRect.pivot = new Vector2(0.5f, 1f);
        promptRect.offsetMin = new Vector2(24f, -52f);
        promptRect.offsetMax = new Vector2(-24f, -10f);

        _vocalTrackPrompt = promptGo.GetComponent<TextMeshProUGUI>();
        _vocalTrackPrompt.font = TMP_Settings.defaultFontAsset;
        _vocalTrackPrompt.fontSize = 24f;
        _vocalTrackPrompt.color = new Color(0.82f, 1f, 0.82f, 1f);
        _vocalTrackPrompt.alignment = TextAlignmentOptions.Center;
        _vocalTrackPrompt.enableWordWrapping = false;
        _vocalTrackPrompt.raycastTarget = false;

        GameObject scrollGo = new GameObject("ScrollArea", typeof(RectTransform), typeof(ScrollRect));
        scrollGo.transform.SetParent(panel, false);
        scrollGo.layer = go.layer;
        RectTransform scrollRect = (RectTransform)scrollGo.transform;
        scrollRect.anchorMin = Vector2.zero;
        scrollRect.anchorMax = Vector2.one;
        scrollRect.offsetMin = new Vector2(18f, 76f);
        scrollRect.offsetMax = new Vector2(-18f, -56f);

        GameObject viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        viewportGo.transform.SetParent(scrollGo.transform, false);
        viewportGo.layer = go.layer;
        RectTransform viewport = (RectTransform)viewportGo.transform;
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = Vector2.zero;
        viewport.offsetMax = Vector2.zero;
        Image viewportImage = viewportGo.GetComponent<Image>();
        viewportImage.color = new Color(1f, 1f, 1f, 0.035f);

        GameObject contentGo = new GameObject("Content", typeof(RectTransform));
        contentGo.transform.SetParent(viewport, false);
        contentGo.layer = go.layer;
        _vocalTrackContent = (RectTransform)contentGo.transform;
        _vocalTrackContent.anchorMin = new Vector2(0f, 1f);
        _vocalTrackContent.anchorMax = new Vector2(1f, 1f);
        _vocalTrackContent.pivot = new Vector2(0.5f, 1f);
        _vocalTrackContent.anchoredPosition = Vector2.zero;
        _vocalTrackContent.sizeDelta = Vector2.zero;

        ScrollRect scroll = scrollGo.GetComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = _vocalTrackContent;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.inertia = true;
        scroll.decelerationRate = 0.12f;
        scroll.scrollSensitivity = 28f;

        CreateOverlayActionButton(panel, "取消", false, CancelVocalTrackSelection);
        CreateOverlayActionButton(panel, "确认", true, ConfirmVocalTrackSelection);

        go.SetActive(false);
        _liveVocalOverlay = rect;
        return rect;
    }

    private bool EnsureVocalSelectionBeforePlay(LiveEntry entry)
    {
        if (entry == null || LiveSelectInfoText == null)
            return false;

        bool songChanged = _vocalSingerSongId != entry.MusicId;
        if (songChanged)
        {
            _vocalSingerSongId = entry.MusicId;
            _liveVocalTrackMap.Clear();
            _pendingVocalTrackMap.Clear();
            RefreshVocalSingerList(entry.MusicId);
        }

        RectTransform overlay = GetOrCreateLiveVocalOverlay();
        if (overlay == null)
            return false;

        RefreshVocalMissingCharacters(entry);
        AfcLog.Mark("[LiveAudio] play-check song=" + entry.MusicId +
            " missing=" + _vocalMissingCharaIds.Count + " tracks=" + _vocalSingerIds.Count);

        if (_vocalSingerIds.Count == 0 || _vocalMissingCharaIds.Count == 0)
        {
            overlay.gameObject.SetActive(false);
            return false;
        }

        bool complete = _vocalMissingCharaIds.All(id =>
            _liveVocalTrackMap.ContainsKey(id) && _liveVocalTrackMap[id] > 0);
        if (complete)
        {
            overlay.gameObject.SetActive(false);
            return false;
        }

        _pendingVocalTrackMap.Clear();
        foreach (KeyValuePair<int, int> pair in _liveVocalTrackMap)
            _pendingVocalTrackMap[pair.Key] = pair.Value;
        NormalizePendingVocalTrackMap();
        string signature = string.Join(",", _vocalMissingCharaIds) + "|" + string.Join(",", _vocalSingerIds);
        if (_vocalTrackUiSignature != signature || _vocalTrackContent == null || _vocalTrackContent.childCount == 0)
        {
            _vocalTrackUiSignature = signature;
            RebuildVocalTrackButtons();
        }
        else
        {
            RefreshVocalTrackSelection();
        }
        overlay.gameObject.SetActive(true);
        overlay.SetAsLastSibling();
        AfcLog.Mark("[LiveAudio] selection shown song=" + entry.MusicId +
            " missingIds=" + string.Join(",", _vocalMissingCharaIds));
        return true;
    }

    private void RefreshVocalSingerList(int songId)
    {
        _vocalSingerIds.Clear();
        if (Main == null || Main.AbSounds == null)
            return;

        Regex pattern = new Regex(
            "snd_bgm_live_" + songId + "_chara_?([0-9]{4})",
            RegexOptions.IgnoreCase);
        HashSet<int> seen = new HashSet<int>();

        foreach (UmaDatabaseEntry entry in Main.AbSounds)
        {
            if (entry == null || string.IsNullOrEmpty(entry.Name) ||
                !entry.Name.EndsWith(".awb", StringComparison.OrdinalIgnoreCase))
                continue;

            Match match = pattern.Match(entry.Name);
            if (!match.Success || !int.TryParse(match.Groups[1].Value, out int id) || id <= 0)
                continue;
            // Check the candidate path directly. FilePath performs extra cache
            // validation and is too expensive when called for every sound entry.
            if (!string.IsNullOrEmpty(entry.Path) && !File.Exists(entry.Path))
                continue;
            if (seen.Add(id))
                _vocalSingerIds.Add(id);
        }

        _vocalSingerIds.Sort();
        Debug.Log($"[LiveAudio] Song {songId}: {_vocalSingerIds.Count} local vocal tracks");
        AfcLog.Mark("[LiveAudio] tracks song=" + songId + " count=" + _vocalSingerIds.Count);
    }

    private void RefreshVocalMissingCharacters(LiveEntry entry)
    {
        _vocalMissingCharaIds.Clear();
        List<LiveCharacterLoadData> cast = ResolveCurrentLiveCast(entry);
        if (cast == null || cast.Count == 0)
            return;

        // The viewer can expose all cast slots in multi-character Lives. The
        // audio plan still uses the authored singer-part count internally, but
        // the replacement UI must also cover later slots that have no track.
        int singerCount = cast.Count;
        // Keep the part count read for diagnostics and cache warmup, without
        // hiding later cast members that can be missing a vocal track.
        int authoredSingerCount = ReadLiveSingerCount(entry);

        HashSet<int> trackIds = new HashSet<int>(_vocalSingerIds);
        HashSet<int> seenCharacters = new HashSet<int>();
        for (int i = 0; i < singerCount; i++)
        {
            LiveCharacterLoadData item = cast[i];
            if (item == null || item.CharaEntry == null)
                continue;
            int charaId = item.CharaEntry.Id;
            if (charaId <= 0 || trackIds.Contains(charaId) || !seenCharacters.Add(charaId))
                continue;
            _vocalMissingCharaIds.Add(charaId);
        }

        string missingIds = string.Join(",", _vocalMissingCharaIds);
        Debug.Log($"[LiveAudio] Song {entry.MusicId}: missing tracks for {_vocalMissingCharaIds.Count} character(s), cast={singerCount}, authoredSingers={authoredSingerCount}, ids={missingIds}");
        AfcLog.Mark("[LiveAudio] missing song=" + entry.MusicId + " count=" + _vocalMissingCharaIds.Count +
            " cast=" + singerCount + " authoredSingers=" + authoredSingerCount + " ids=" + missingIds);
    }

    private List<LiveCharacterLoadData> ResolveCurrentLiveCast(LiveEntry entry)
    {
        if (LiveSelectList == null || LiveSelectList.content == null)
            return new List<LiveCharacterLoadData>();

        LiveCharacterSelect[] slots = LiveSelectList.content.GetComponentsInChildren<LiveCharacterSelect>();
        if (slots == null || slots.Length == 0)
            return new List<LiveCharacterLoadData>();

        try
        {
            return LiveFormationLoader.PrepareCharacters(
                entry, LiveCharacterLoadData.CaptureAll(slots), true, 0,
                UseRecommendedLive, CaptureFixedLiveOverrides(entry));
        }
        catch (Exception error)
        {
            Debug.LogWarning($"[LiveAudio] Could not resolve current cast: {error.Message}");
            return new List<LiveCharacterLoadData>();
        }
    }

    private int ReadLiveSingerCount(LiveEntry entry)
    {
        if (_vocalSingerCountSongId == entry.MusicId)
            return _vocalSingerCount;
        if (Main == null || Main.AbList == null)
            return 0;

        string path = string.Format("live/musicscores/m{0}/m{0}_part", entry.MusicId);
        if (!Main.AbList.TryGetValue(path, out UmaDatabaseEntry partAsset) || partAsset == null)
            return 0;

        int count = 0;
        try
        {
            AssetBundle bundle = UmaAssetManager.LoadAssetBundle(partAsset);
            TextAsset partData = bundle == null ? null : bundle.LoadAsset<TextAsset>($"m{entry.MusicId}_part");
            if (partData != null)
                count = new PartEntry(partData.text).SingerCount;
        }
        catch (Exception error)
        {
            Debug.LogWarning($"[LiveAudio] Could not read singer count for {entry.MusicId}: {error.Message}");
        }
        finally
        {
            UmaAssetManager.UnloadAssetBundle(partAsset, false);
        }
        _vocalSingerCountSongId = entry.MusicId;
        _vocalSingerCount = count;
        return count;
    }

    private void NormalizePendingVocalTrackMap()
    {
        HashSet<int> missing = new HashSet<int>(_vocalMissingCharaIds);
        HashSet<int> providers = new HashSet<int>(_vocalSingerIds);
        List<int> remove = new List<int>();
        foreach (KeyValuePair<int, int> pair in _pendingVocalTrackMap)
            if (!missing.Contains(pair.Key) || !providers.Contains(pair.Value))
                remove.Add(pair.Key);
        foreach (int key in remove)
            _pendingVocalTrackMap.Remove(key);

        foreach (int charaId in _vocalMissingCharaIds)
        {
            if (_pendingVocalTrackMap.ContainsKey(charaId))
                continue;
            int provider = _vocalSingerIds.Find(id => id != charaId);
            if (provider <= 0)
                provider = _vocalSingerIds[0];
            _pendingVocalTrackMap[charaId] = provider;
        }
    }

    private void RebuildVocalTrackButtons()
    {
        if (_vocalTrackContent == null || _vocalTrackPrompt == null)
            return;

        for (int i = _vocalTrackContent.childCount - 1; i >= 0; i--)
        {
            GameObject child = _vocalTrackContent.GetChild(i).gameObject;
            child.SetActive(false);
            Destroy(child);
        }
        _vocalTrackLabels.Clear();

        _vocalTrackPrompt.text = "当前缺少音轨的角色";
        float y = 0f;
        foreach (int charaId in _vocalMissingCharaIds)
        {
            int rows = Mathf.CeilToInt(_vocalSingerIds.Count / (float)VocalTrackColumns);
            float groupHeight = 34f + rows * VocalTrackCellHeight + 8f;

            GameObject groupGo = new GameObject("Missing_" + charaId, typeof(RectTransform));
            groupGo.transform.SetParent(_vocalTrackContent, false);
            groupGo.layer = _vocalTrackContent.gameObject.layer;
            RectTransform group = (RectTransform)groupGo.transform;
            group.anchorMin = new Vector2(0f, 1f);
            group.anchorMax = new Vector2(1f, 1f);
            group.pivot = new Vector2(0.5f, 1f);
            group.anchoredPosition = new Vector2(0f, -y);
            group.sizeDelta = new Vector2(0f, groupHeight);

            GameObject headerGo = new GameObject("CharacterName", typeof(RectTransform), typeof(TextMeshProUGUI));
            headerGo.transform.SetParent(group, false);
            headerGo.layer = groupGo.layer;
            RectTransform headerRect = (RectTransform)headerGo.transform;
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.anchoredPosition = Vector2.zero;
            headerRect.sizeDelta = new Vector2(0f, 30f);

            TextMeshProUGUI header = headerGo.GetComponent<TextMeshProUGUI>();
            header.font = TMP_Settings.defaultFontAsset;
            header.fontSize = 22f;
            header.color = new Color(0.84f, 1f, 0.84f, 1f);
            header.alignment = TextAlignmentOptions.Center;
            header.enableWordWrapping = false;
            header.raycastTarget = false;
            header.text = charaId + " " + GetVocalCharacterName(charaId);

            GameObject gridGo = new GameObject("Tracks", typeof(RectTransform), typeof(GridLayoutGroup));
            gridGo.transform.SetParent(group, false);
            gridGo.layer = groupGo.layer;
            RectTransform gridRect = (RectTransform)gridGo.transform;
            gridRect.anchorMin = new Vector2(0f, 1f);
            gridRect.anchorMax = new Vector2(1f, 1f);
            gridRect.pivot = new Vector2(0.5f, 1f);
            gridRect.anchoredPosition = new Vector2(0f, -32f);
            gridRect.sizeDelta = new Vector2(0f, rows * VocalTrackCellHeight);

            GridLayoutGroup grid = gridGo.GetComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = VocalTrackColumns;
            grid.cellSize = new Vector2(VocalTrackButtonWidth, VocalTrackButtonHeight);
            grid.spacing = new Vector2(8f, 6f);
            grid.padding = new RectOffset(2, 2, 2, 2);
            grid.childAlignment = TextAnchor.UpperLeft;

            Dictionary<int, TextMeshProUGUI> labels = new Dictionary<int, TextMeshProUGUI>();
            _vocalTrackLabels[charaId] = labels;
            foreach (int providerId in _vocalSingerIds)
            {
                int capturedMissing = charaId;
                int capturedProvider = providerId;
                GameObject buttonGo = new GameObject("Provider_" + providerId, typeof(RectTransform), typeof(Image), typeof(Button));
                buttonGo.transform.SetParent(gridGo.transform, false);
                buttonGo.layer = groupGo.layer;

                Image image = buttonGo.GetComponent<Image>();
                image.color = new Color(0.22f, 0.32f, 0.24f, 0.96f);
                ApplyRounded(image);
                Button button = buttonGo.GetComponent<Button>();
                button.targetGraphic = image;
                button.onClick.AddListener(() => SelectVocalTrack(capturedMissing, capturedProvider));

                GameObject labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
                labelGo.transform.SetParent(buttonGo.transform, false);
                labelGo.layer = groupGo.layer;
                RectTransform labelRect = (RectTransform)labelGo.transform;
                labelRect.anchorMin = Vector2.zero;
                labelRect.anchorMax = Vector2.one;
                labelRect.offsetMin = new Vector2(8f, 2f);
                labelRect.offsetMax = new Vector2(-8f, -2f);

                TextMeshProUGUI label = labelGo.GetComponent<TextMeshProUGUI>();
                label.font = TMP_Settings.defaultFontAsset;
                label.fontSize = 20f;
                label.color = new Color(0.96f, 0.98f, 0.96f, 1f);
                label.alignment = TextAlignmentOptions.Center;
                label.enableWordWrapping = false;
                label.raycastTarget = false;
                labels[providerId] = label;
            }

            y += groupHeight + 8f;
        }

        _vocalTrackContent.sizeDelta = new Vector2(0f, Mathf.Max(1f, y));
        RefreshVocalTrackSelection();
    }

    private void RefreshVocalTrackSelection()
    {
        foreach (KeyValuePair<int, Dictionary<int, TextMeshProUGUI>> charaPair in _vocalTrackLabels)
        {
            int selected = -1;
            _pendingVocalTrackMap.TryGetValue(charaPair.Key, out selected);
            foreach (KeyValuePair<int, TextMeshProUGUI> providerPair in charaPair.Value)
            {
                bool isSelected = providerPair.Key == selected;
                providerPair.Value.text = (isSelected ? "✓ " : string.Empty) + GetVocalCharacterName(providerPair.Key);
                providerPair.Value.color = isSelected
                    ? new Color(0.55f, 1f, 0.55f, 1f)
                    : new Color(0.92f, 0.92f, 0.92f, 1f);
                Image background = providerPair.Value.transform.parent.GetComponent<Image>();
                if (background != null)
                    background.color = isSelected
                        ? new Color(0.24f, 0.62f, 0.30f, 1f)
                        : new Color(0.22f, 0.32f, 0.24f, 0.96f);
            }
        }
    }

    private string GetVocalCharacterName(int charaId)
    {
        if (Main != null && Main.Characters != null)
        {
            foreach (CharaEntry character in Main.Characters)
            {
                if (character == null || character.Id != charaId)
                    continue;
                return Config.Instance.Language == Language.En && !string.IsNullOrEmpty(character.EnName)
                    ? character.EnName
                    : character.Name;
            }
        }

        if (Main != null && Main.MobCharacters != null)
        {
            foreach (CharaEntry character in Main.MobCharacters)
                if (character != null && character.Id == charaId)
                    return character.Name;
        }

        return charaId.ToString();
    }

    private void SelectVocalTrack(int missingCharaId, int providerCharaId)
    {
        if (missingCharaId <= 0 || providerCharaId <= 0)
            return;
        _pendingVocalTrackMap[missingCharaId] = providerCharaId;
        RefreshVocalTrackSelection();
    }

    private void ConfirmVocalTrackSelection()
    {
        _liveVocalTrackMap.Clear();
        foreach (KeyValuePair<int, int> pair in _pendingVocalTrackMap)
            _liveVocalTrackMap[pair.Key] = pair.Value;
        ApplyLiveVocalTrackMap();
        HideLiveVocalOverlay();
        Debug.Log($"[LiveAudio] confirmed {_liveVocalTrackMap.Count} character track mapping(s)");
        if (_resumePlayAfterVocalConfirm)
            StartLivePlay();
    }

    private void CancelVocalTrackSelection()
    {
        _resumePlayAfterVocalConfirm = false;
        HideLiveVocalOverlay();
        Debug.Log("[LiveAudio] cancelled character track mapping edit");
    }

    private void HideLiveVocalOverlay()
    {
        if (_liveVocalOverlay != null)
            _liveVocalOverlay.gameObject.SetActive(false);
        _pendingVocalTrackMap.Clear();
    }

    private void ApplyLiveVocalTrackMap()
    {
        Gallop.Live.Director director = Gallop.Live.Director.instance;
        if (director != null)
            director.SetVocalTrackMap(_liveVocalTrackMap);
    }

    private void CreateOverlayActionButton(RectTransform parent, string label, bool rightSide, UnityAction action)
    {
        GameObject buttonGo = new GameObject(label, typeof(RectTransform), typeof(Image), typeof(Button));
        buttonGo.transform.SetParent(parent, false);
        buttonGo.layer = parent.gameObject.layer;
        RectTransform rect = (RectTransform)buttonGo.transform;
        rect.anchorMin = new Vector2(rightSide ? 1f : 0f, 0f);
        rect.anchorMax = rect.anchorMin;
        rect.pivot = new Vector2(rightSide ? 1f : 0f, 0f);
        rect.anchoredPosition = new Vector2(rightSide ? -24f : 24f, 16f);
        rect.sizeDelta = new Vector2(260f, 48f);

        Image image = buttonGo.GetComponent<Image>();
        image.color = rightSide
            ? new Color(0.24f, 0.62f, 0.30f, 0.98f)
            : new Color(0.28f, 0.34f, 0.30f, 0.98f);
        ApplyRounded(image);
        Button button = buttonGo.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(action);

        GameObject labelGo = new GameObject("Label", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelGo.transform.SetParent(buttonGo.transform, false);
        labelGo.layer = buttonGo.layer;
        RectTransform labelRect = (RectTransform)labelGo.transform;
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(6f, 2f);
        labelRect.offsetMax = new Vector2(-6f, -2f);
        TextMeshProUGUI text = labelGo.GetComponent<TextMeshProUGUI>();
        text.font = TMP_Settings.defaultFontAsset;
        text.fontSize = 20f;
        text.color = new Color(0.95f, 1f, 0.95f, 1f);
        text.alignment = TextAlignmentOptions.Center;
        text.enableWordWrapping = false;
        text.raycastTarget = false;
        text.text = label;
    }

    private static void ApplyRounded(Image image)
    {
        if (image == null)
            return;
        if (_roundedSprite == null)
            _roundedSprite = CreateRoundedSprite();
        image.sprite = _roundedSprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 1f;
    }

    private static Sprite CreateRoundedSprite()
    {
        const int size = 64;
        const int radius = 14;
        Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        texture.name = "VocalRoundedButton";
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        Color32 clear = new Color32(255, 255, 255, 0);
        Color32 solid = new Color32(255, 255, 255, 255);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                int dx = Mathf.Max(radius - x, x - (size - 1 - radius));
                int dy = Mathf.Max(radius - y, y - (size - 1 - radius));
                bool inside = dx <= 0 || dy <= 0 || dx * dx + dy * dy <= radius * radius;
                texture.SetPixel(x, y, inside ? (Color)solid : (Color)clear);
            }
        }
        texture.Apply(false, true);
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f),
            100f, 0, SpriteMeshType.FullRect, new Vector4(18f, 18f, 18f, 18f));
    }

    private Button CreateCompactButton(string label, Transform parent, Vector2 position,
        Vector2 size, int fontSize, UnityAction action)
    {
        RectTransform rect = LiveRenderUI.Panel(label, parent, size);
        rect.anchoredPosition = position;
        rect.GetComponent<Image>().color = new Color(0.20f, 0.30f, 0.42f, 1f);

        Button button = rect.gameObject.AddComponent<Button>();
        button.targetGraphic = rect.GetComponent<Image>();
        button.onClick.AddListener(action);

        LiveRenderUI.Text(label, rect, Vector2.zero, size - new Vector2(8f, 6f), fontSize);
        return button;
    }
}
