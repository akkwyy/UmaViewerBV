using System;
using System.Collections.Generic;
using System.IO;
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
    private const int VocalTrackColumns = 4;
    private const float VocalTrackButtonWidth = 164f;
    private const float VocalTrackButtonHeight = 40f;
    private const float VocalTrackCellHeight = 46f;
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

        GameObject go = new GameObject("LiveVocalOverlay", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.transform.SetAsLastSibling();
        go.layer = LiveSelectPannel.layer;

        RectTransform rect = (RectTransform)go.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(18f, -336f);
        rect.offsetMax = new Vector2(-18f, -16f);

        Image background = go.GetComponent<Image>();
        background.color = new Color(0f, 0f, 0f, 0.78f);
        background.raycastTarget = true;

        GameObject promptGo = new GameObject("Prompt", typeof(RectTransform), typeof(TextMeshProUGUI));
        promptGo.transform.SetParent(go.transform, false);
        promptGo.layer = go.layer;
        RectTransform promptRect = (RectTransform)promptGo.transform;
        promptRect.anchorMin = new Vector2(0f, 1f);
        promptRect.anchorMax = new Vector2(1f, 1f);
        promptRect.pivot = new Vector2(0.5f, 1f);
        promptRect.offsetMin = new Vector2(18f, -42f);
        promptRect.offsetMax = new Vector2(-18f, -8f);

        _vocalTrackPrompt = promptGo.GetComponent<TextMeshProUGUI>();
        _vocalTrackPrompt.font = TMP_Settings.defaultFontAsset;
        _vocalTrackPrompt.fontSize = 20f;
        _vocalTrackPrompt.color = new Color(0.82f, 1f, 0.82f, 1f);
        _vocalTrackPrompt.alignment = TextAlignmentOptions.MidlineLeft;
        _vocalTrackPrompt.enableWordWrapping = false;
        _vocalTrackPrompt.raycastTarget = false;

        GameObject scrollGo = new GameObject("ScrollArea", typeof(RectTransform), typeof(ScrollRect));
        scrollGo.transform.SetParent(go.transform, false);
        scrollGo.layer = go.layer;
        RectTransform scrollRect = (RectTransform)scrollGo.transform;
        scrollRect.anchorMin = Vector2.zero;
        scrollRect.anchorMax = Vector2.one;
        scrollRect.offsetMin = new Vector2(12f, 66f);
        scrollRect.offsetMax = new Vector2(-12f, -46f);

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

        CreateOverlayActionButton(rect, "取消", false, CancelVocalTrackSelection);
        CreateOverlayActionButton(rect, "确认", true, ConfirmVocalTrackSelection);

        go.SetActive(false);
        _liveVocalOverlay = rect;
        return rect;
    }

    private void EnsureLiveVocalPanel(LiveEntry entry)
    {
        if (entry == null || LiveSelectInfoText == null)
            return;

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
            return;

        bool editing = overlay.gameObject.activeSelf;
        RefreshVocalMissingCharacters(entry);

        if (_vocalMissingCharaIds.Count == 0 || _vocalSingerIds.Count == 0)
        {
            overlay.gameObject.SetActive(false);
            return;
        }

        if (!editing)
        {
            _pendingVocalTrackMap.Clear();
            foreach (KeyValuePair<int, int> pair in _liveVocalTrackMap)
                _pendingVocalTrackMap[pair.Key] = pair.Value;
        }

        NormalizePendingVocalTrackMap();
        RebuildVocalTrackButtons();
        overlay.gameObject.SetActive(true);
        overlay.SetAsLastSibling();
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
            if (!string.IsNullOrEmpty(entry.FilePath) && !File.Exists(entry.FilePath))
                continue;

            Match match = pattern.Match(entry.Name);
            if (match.Success &&
                int.TryParse(match.Groups[1].Value, out int id) &&
                id > 0 && seen.Add(id))
            {
                _vocalSingerIds.Add(id);
            }
        }

        _vocalSingerIds.Sort();
        Debug.Log($"[LiveAudio] Song {songId}: {_vocalSingerIds.Count} local vocal tracks");
    }

    private void RefreshVocalMissingCharacters(LiveEntry entry)
    {
        _vocalMissingCharaIds.Clear();
        List<LiveCharacterLoadData> cast = ResolveCurrentLiveCast(entry);
        if (cast == null || cast.Count == 0)
            return;

        int singerCount = ReadLiveSingerCount(entry);
        if (singerCount <= 0)
            singerCount = Math.Min(7, cast.Count);
        singerCount = Math.Min(Math.Min(7, singerCount), cast.Count);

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

        Debug.Log($"[LiveAudio] Song {entry.MusicId}: missing tracks for {_vocalMissingCharaIds.Count} character(s), singers={singerCount}");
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
        if (Main == null || Main.AbList == null)
            return 0;

        string path = string.Format("live/musicscores/m{0}/m{0}_part", entry.MusicId);
        if (!Main.AbList.TryGetValue(path, out UmaDatabaseEntry partAsset) || partAsset == null)
            return 0;

        try
        {
            AssetBundle bundle = UmaAssetManager.LoadAssetBundle(partAsset);
            TextAsset partData = bundle == null ? null : bundle.LoadAsset<TextAsset>($"m{entry.MusicId}_part");
            return partData == null ? 0 : new PartEntry(partData.text).SingerCount;
        }
        catch (Exception error)
        {
            Debug.LogWarning($"[LiveAudio] Could not read singer count for {entry.MusicId}: {error.Message}");
            return 0;
        }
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
            header.fontSize = 20f;
            header.color = new Color(0.78f, 1f, 0.78f, 1f);
            header.alignment = TextAlignmentOptions.MidlineLeft;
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
                image.color = new Color(0.18f, 0.22f, 0.18f, 0.98f);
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
                label.fontSize = 18f;
                label.color = new Color(0.92f, 0.92f, 0.92f, 1f);
                label.alignment = TextAlignmentOptions.MidlineLeft;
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
                        ? new Color(0.18f, 0.48f, 0.24f, 1f)
                        : new Color(0.18f, 0.22f, 0.18f, 0.98f);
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
    }

    private void CancelVocalTrackSelection()
    {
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
        rect.anchoredPosition = new Vector2(rightSide ? -20f : 20f, 14f);
        rect.sizeDelta = new Vector2(190f, 44f);

        Image image = buttonGo.GetComponent<Image>();
        image.color = rightSide
            ? new Color(0.20f, 0.52f, 0.26f, 1f)
            : new Color(0.24f, 0.24f, 0.24f, 1f);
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
