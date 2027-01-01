using System;
using System.Collections.Generic;
using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using DiceKingdoms.Interface;
using DiceKingdoms.Meta;
using TMPro;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using Image = UnityEngine.UI.Image;
using Object = UnityEngine.Object;

namespace ModsMenu;

[BepInPlugin(Id, "Dice Mods Menu", "1.0.1")]
public sealed class Plugin : BasePlugin
{
    public const string Id = "dicekingdoms.modsmenu";
    internal static ManualLogSource L;
    public override void Load()
    {
        L = Log;
        try { Mods.Scan(); } catch (Exception e) { Log.LogError("The mods could not be listed: " + e); return; }
        AddComponent<Menu>();
        Log.LogInfo($"{Mods.All.Count} mods.");
    }
}

// The button and the window hang on the main menu, so they exist only there.
public sealed class Menu : MonoBehaviour
{
    public Menu(IntPtr pointer) : base(pointer) { }

    const int Rows = 8;
    const float W = 940, H = 720;
    sealed class Btn { public BaseButton Game; public TextMeshProUGUI Text; public GameObject Body; }
    sealed class Row { public GameObject Body; public TextMeshProUGUI Name, About; public Btn Switch; public Mod Mod; }

    Transform _menu;
    Btn _open, _quit, _prev, _next, _close;
    GameObject _window;
    TextMeshProUGUI _title, _note, _friends, _page;
    readonly List<Row> _rows = new();
    int _first;
    float _look;
    bool _failed, _dirty;

    static bool Ukrainian
    {
        get
        {
            if (!LocalizationSettings.HasSettings) return false;
            var l = LocalizationSettings.SelectedLocale;
            return l != null && l.Identifier.Code == "uk";
        }
    }
    static string T(string uk, string en) => Ukrainian ? uk : en;
    static string T((string uk, string en) s) => Ukrainian ? s.uk : s.en;

    internal static Menu Only;
    void Awake() => Only = this;

    void Update()
    {
        if (_failed || Time.unscaledTime < _look && !_dirty) return;
        _look = Time.unscaledTime + 0.5f;
        _dirty = false;
        try
        {
            if (_menu == null)
            {
                var m = Object.FindObjectOfType<MainMenu>();
                if (m == null) return;
                Build(m.transform);
            }
            Show();
        }
        catch (Exception e) { _failed = true; Plugin.L.LogError("Menu: " + e); }
    }

    // ---- building
    static void Put(RectTransform r, float x, float y, float w, float h) // from the top left corner of the parent
    {
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0, 1);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(w, h);
        r.localScale = Vector3.one;
    }

    static void Fill(RectTransform r)
    {
        r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = new Vector2(0.5f, 0.5f);
        r.offsetMin = r.offsetMax = Vector2.zero;
    }

    static RectTransform New(string name, Transform parent)
    {
        var go = new GameObject(name);
        go.layer = parent.gameObject.layer;
        var r = go.AddComponent<RectTransform>();
        go.transform.SetParent(parent, false);
        return r;
    }

    Transform _model; // a button of the main menu

    TextMeshProUGUI Text(Transform parent, float size, TextAlignmentOptions align, float x, float y, float w, float h)
    {
        var from = _model.Find("Top/Label").GetComponent<TextMeshProUGUI>();
        var r = New("text", parent);
        var l = r.gameObject.AddComponent<TextMeshProUGUI>();
        l.font = from.font; l.fontSharedMaterial = from.fontSharedMaterial;
        l.fontSize = size; l.alignment = align; l.color = Color.white; l.raycastTarget = false; l.enableWordWrapping = false;
        Put(r, x, y, w, h);
        return l;
    }

    Btn Button(Transform parent, float size, Action click)
    {
        var go = Object.Instantiate(_model.gameObject, parent);
        go.name = "mods-button";
        var label = go.transform.Find("Top/Label").gameObject;
        foreach (var c in label.GetComponents<MonoBehaviour>()) if (c.TryCast<TextMeshProUGUI>() == null) Object.DestroyImmediate(c); // would write the old text again
        var text = label.GetComponent<TextMeshProUGUI>();
        text.enableAutoSizing = true; text.fontSizeMin = 12; text.fontSizeMax = size;
        var button = go.GetComponent<BaseButton>();
        button.onClick = (Il2CppSystem.Action)(Action)(() => { try { click(); _dirty = true; } catch (Exception e) { Plugin.L.LogError("Button: " + e); } });
        return new Btn { Game = button, Text = text, Body = go };
    }

    static Image Picture(Transform parent, Image like, Color colour)
    {
        var i = New(like.sprite.name, parent).gameObject.AddComponent<Image>();
        i.sprite = like.sprite; i.type = like.type; i.color = colour; i.pixelsPerUnitMultiplier = like.pixelsPerUnitMultiplier;
        Fill(i.rectTransform);
        return i;
    }

    void Build(Transform menu)
    {
        var canvas = menu.Find("Canvas");
        var left = canvas.Find("Left/Left Buttons");
        _model = left.Find("Custom Game");
        _rows.Clear();
        _first = 0;

        _open = Button(left, 24, () => { _window.SetActive(!_window.activeSelf); _window.transform.SetAsLastSibling(); });
        var own = _open.Body.GetComponent<LayoutElement>();
        if (own == null) own = _open.Body.AddComponent<LayoutElement>();
        own.ignoreLayout = true; // the game's own buttons stay where they are
        var at = _open.Body.GetComponent<RectTransform>();
        at.anchorMin = at.anchorMax = new Vector2(0, 1); at.pivot = new Vector2(0.5f, 0.5f);
        at.anchoredPosition = new Vector2(140, -832); at.sizeDelta = new Vector2(220, 56);

        var root = New("mods-window", canvas);
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
        root.anchoredPosition = new Vector2(60, 0); root.sizeDelta = new Vector2(W, H);
        _window = root.gameObject;
        _window.SetActive(false);
        Picture(root, left.Find("Frame/Background").GetComponent<Image>(), Color.white).raycastTarget = true;
        Picture(root, left.Find("Frame/Ornament").GetComponent<Image>(), Color.white).raycastTarget = false;

        _title = Text(root, 40, TextAlignmentOptions.Center, 0, 24, W, 56);
        _close = Button(root, 22, () => _window.SetActive(false));
        Put(_close.Body.GetComponent<RectTransform>(), W - 66, 18, 46, 46);
        for (int i = 0; i < Rows; i++)
        {
            var body = New("row", root);
            Put(body, 48, 98 + i * 60, W - 96, 56);
            var row = new Row { Body = body.gameObject };
            row.Name = Text(body, 25, TextAlignmentOptions.Left, 0, 2, 560, 30);
            row.About = Text(body, 17, TextAlignmentOptions.Left, 0, 31, 600, 24);
            row.Switch = Button(body, 21, () => { if (row.Mod != null) Mods.Switch(row.Mod, !row.Mod.On); });
            Put(row.Switch.Body.GetComponent<RectTransform>(), W - 96 - 220, 5, 220, 46);
            _rows.Add(row);
        }
        _prev = Button(root, 22, () => _first -= Rows); Put(_prev.Body.GetComponent<RectTransform>(), W - 220, 584, 50, 40);
        _next = Button(root, 22, () => _first += Rows); Put(_next.Body.GetComponent<RectTransform>(), W - 98, 584, 50, 40);
        _page = Text(root, 20, TextAlignmentOptions.Center, W - 168, 584, 68, 40);
        _friends = Text(root, 18, TextAlignmentOptions.Left, 48, 628, 560, 26);
        _note = Text(root, 20, TextAlignmentOptions.Left, 48, 658, 560, 30);
        _note.color = new Color(1f, 0.85f, 0.5f);
        _quit = Button(root, 22, () => Application.Quit());
        Put(_quit.Body.GetComponent<RectTransform>(), W - 48 - 220, 640, 220, 52);
        _menu = menu;
    }

    // ---- contents
    static void Set(Btn b, string text, bool on, Color colour)
    {
        if (b.Text.text != text) b.Text.text = text;
        if (b.Game.Interactable != on) b.Game.Interactable = on;
        b.Text.color = colour;
    }

    static readonly Color Green = new(0.55f, 0.95f, 0.55f), Red = new(1f, 0.55f, 0.5f), Grey = new(1f, 1f, 1f, 0.5f);

    void Show()
    {
        Set(_open, T("Модифікації", "Mods"), true, Color.white);
        if (!_window.activeSelf) return;
        _title.text = T("Модифікації", "Mods");
        Set(_close, "X", true, Color.white);
        var all = Mods.All;
        _first = Math.Clamp(_first, 0, Math.Max(0, (all.Count - 1) / Rows * Rows));
        for (int i = 0; i < Rows; i++)
        {
            var row = _rows[i];
            var mod = _first + i < all.Count ? all[_first + i] : null;
            row.Mod = mod;
            row.Body.SetActive(mod != null);
            if (mod == null) continue;
            row.Name.text = T(mod.Name) + $" <size=70%><color=#ffffff80>{mod.Version}</color></size>";
            row.Name.color = mod.On ? Color.white : Grey;
            var users = Mods.Users(mod);
            string about = T(mod.About) ?? "";
            if (users.Count > 0 && !mod.Always)
            {
                var names = new List<string>();
                foreach (var u in users) names.Add(T(u.Name));
                about += (about == "" ? "" : ". ") + T("Потрібен: ", "Needed by: ") + string.Join(", ", names);
            }
            row.About.text = about;
            row.About.color = Grey;
            if (mod.Always && mod.On) Set(row.Switch, T("Завжди увімкнено", "Always on"), false, Grey);
            else if (users.Count > 0) Set(row.Switch, T("Увімкнено", "On"), false, Grey);
            else Set(row.Switch, mod.On ? T("Увімкнено", "On") : T("Вимкнено", "Off"), true, mod.On ? Green : Red);
        }
        bool pages = all.Count > Rows;
        _prev.Body.SetActive(pages); _next.Body.SetActive(pages); _page.gameObject.SetActive(pages);
        Set(_prev, "<", _first > 0, Color.white); Set(_next, ">", _first + Rows < all.Count, Color.white);
        _page.text = $"{_first / Rows + 1}/{(all.Count - 1) / Rows + 1}";
        _friends.text = T("У грі з друзями набір модів має бути однаковий", "To play together everybody needs the same mods");
        _friends.color = Grey;
        bool changed = Mods.Changed;
        _note.text = changed ? T("Зміни запрацюють після перезапуску гри", "The changes work after a restart of the game") : "";
        _quit.Body.SetActive(changed);
        Set(_quit, T("Закрити гру", "Close the game"), true, Color.white);
    }
}
