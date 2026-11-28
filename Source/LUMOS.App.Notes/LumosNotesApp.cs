using System.Globalization;
using System.Text;
using LUMOS.Sdk;
using LUMOS.UI;
using LUMOS.Core;

namespace LUMOS.App.Notes;

public sealed class LumosNotesApp : ILumosApp
{
    private readonly ILumosAppContext _ctx;
    private LumuiConfirmDialog? _confirm;
    private readonly List<(String FileName, String Title, String Preview, String Modified)> _notesList = [];
    private Boolean _noteEditorOpen;
    private String _activeNoteFile = String.Empty;
    private String _noteTitle = String.Empty;
    private String _noteBody = String.Empty;
    private Int32 _noteFocusField = 1; // 0=Title, 1=Body
    private Boolean _noteKeyboardOpen;

    public LumosNotesApp(ILumosAppContext ctx)
    {
        _ctx = ctx;
        LoadNotesIndex();
    }

    public String AppId => AppModule.Manifest.Id;
    public LumosAppManifest Manifest => AppModule.Manifest;

    public IReadOnlyList<LumosContextMenuItem>? GetContextMenuAt(Int32 x, Int32 y)
    {
        if (!_noteEditorOpen) return null;
        List<LumosContextMenuItem> items = [new("copy", "Copy", LumuiDesignTokens.Glyphs.FileLines)];
        if (LumosClipboardStore.Current.Kind == LumosClipboardKind.Text)
        {
            items.Add(new("paste", "Paste", LumuiDesignTokens.Glyphs.Plus));
        }

        return items;
    }

    public Boolean HandleContextMenuAction(String actionId, Int32 x, Int32 y) => actionId switch
    {
        "copy" => TryCopySelection(),
        "paste" => TryPasteClipboard(),
        _ => false
    };

    public Boolean TryCopySelection()
    {
        if (!_noteEditorOpen) return false;
        String text = _noteFocusField == 0 ? _noteTitle : _noteBody;
        if (String.IsNullOrEmpty(text)) text = !String.IsNullOrEmpty(_noteBody) ? _noteBody : _noteTitle;
        if (String.IsNullOrEmpty(text)) return false;
        LumosClipboardStore.SetText(text);
        return true;
    }

    public Boolean TryCutSelection()
    {
        if (!_noteEditorOpen) return false;
        if (!TryCopySelection()) return false;
        if (_noteFocusField == 0) _noteTitle = String.Empty;
        else _noteBody = String.Empty;
        return true;
    }

    public Boolean TryPasteClipboard()
    {
        if (!_noteEditorOpen) return false;
        LumosClipboardData clip = LumosClipboardStore.Current;
        if (clip.Kind != LumosClipboardKind.Text || String.IsNullOrEmpty(clip.Text)) return false;
        if (_noteFocusField == 0)
        {
            _noteTitle += clip.Text.Replace("\r", String.Empty).Replace("\n", " ");
        }
        else
        {
            _noteBody += clip.Text.Replace("\r", String.Empty);
        }

        return true;
    }

    public Boolean OnHardwareBack()
    {
        if (_confirm is not null) { _confirm = null; return true; }
        if (_noteEditorOpen)
        {
            if (_noteKeyboardOpen) { _noteKeyboardOpen = false; return true; }
            SaveActiveNote();
            _noteEditorOpen = false;
            LoadNotesIndex();
            return true;
        }
        return false;
    }

    public void Render(FramebufferCanvas fb, List<HitBox> hits, LiteTheme th, Int32 barH, Int32 navH)
    {
        fb.FillRect(0, 0, fb.Width, fb.Height, th.Bg);
        Int32 pad = LumuiChrome.PagePad(fb);
        Int32 fw = fb.Width - (pad * 2);

        if (!_ctx.System.Permissions.IsGranted(AppId, LumosPermission.StorageFiles))
        {
            Int32 py = LumuiChrome.DrawPageHeader(fb, hits, th, barH, "NOTEBOOK", "Notes");
            DrawPermissionBlocked(fb, hits, th, pad, py, fw, "Storage permission is disabled.");
            return;
        }

        if (!_noteEditorOpen)
        {
            Int32 y = LumuiChrome.DrawPageHeader(fb, hits, th, barH, "NOTEBOOK", "Notes");
            Int32 appBarH = LumuiChrome.AppBarHeight(fb);
            Int32 listBot = fb.Height - navH - appBarH - fb.Sc(8);

            if (_notesList.Count == 0)
            {
                LumuiChrome.DrawEmptyState(fb, hits, th, y, listBot, LumuiDesignTokens.Glyphs.StickyNote, "No notes yet");
            }
            else
            {
                Int32 rh = fb.Sc(62);
                for (Int32 i = 0; i < _notesList.Count && y + rh <= listBot; i++)
                {
                    LumuiChrome.DrawDetailRow(fb, hits, th, pad, y, fw, rh, LumuiDesignTokens.Glyphs.StickyNote, null, _notesList[i].Title, _notesList[i].Preview, _notesList[i].Modified, LiteAction.NotesOpen, i, showAccentBar: true);
                    y += rh + fb.Sc(7);
                }
            }

            ReadOnlySpan<LumuiAppBarItem> bar =
            [
                new LumuiAppBarItem(LumuiDesignTokens.Glyphs.Plus, "New", LiteAction.NotesNew, IsAccent: true)
            ];
            LumuiChrome.DrawBottomAppBar(fb, hits, th, navH, bar);
            return;
        }

        Int32 ey = LumuiChrome.DrawPageHeader(fb, hits, th, barH, "NOTE", "Edit", LiteAction.NotesBack, LumuiDesignTokens.Glyphs.ArrowLeft, 0, LiteAction.NotesSave, LumuiDesignTokens.Glyphs.Check);
        Int32 kbH = _noteKeyboardOpen ? LiteUiPrimitives.KeyboardHeight(fb, showSuggestions: false) : 0;
        Int32 appBarEdH = _noteKeyboardOpen ? 0 : LumuiChrome.AppBarHeight(fb);
        Int32 contentBot = fb.Height - navH - kbH - appBarEdH - fb.Sc(10);

        Int32 titleH = fb.Sc(46);
        fb.FillRect(pad, ey, fw, titleH, th.Surface);
        fb.FillRect(pad, ey + titleH - fb.Sc(2), fw, fb.Sc(2), (_noteKeyboardOpen && _noteFocusField == 0) ? th.Accent : th.Hairline);
        String tDisp = String.IsNullOrEmpty(_noteTitle)
            ? (_noteKeyboardOpen && _noteFocusField == 0 ? "|" : "Title")
            : (_noteKeyboardOpen && _noteFocusField == 0 ? _noteTitle + "|" : _noteTitle);
        fb.DrawText(pad + fb.Sc(12), ey + fb.Sc(30), tDisp, fb.TSc(19), 2, String.IsNullOrEmpty(_noteTitle) && !(_noteKeyboardOpen && _noteFocusField == 0) ? th.Ink2 : th.Ink, fw - fb.Sc(24));
        LiteUiPrimitives.AddHit(fb, hits, pad, ey, fw, titleH, LiteAction.NotesFocusField, 0);
        ey += titleH + fb.Sc(10);

        Int32 bodyH = Math.Max(fb.Sc(120), contentBot - ey);
        fb.FillRect(pad, ey, fw, bodyH, th.Surface);
        fb.FillRect(pad, ey, fb.Sc(3), bodyH, (_noteKeyboardOpen && _noteFocusField == 1) ? th.Accent : th.Hairline);
        String bDisp = String.IsNullOrEmpty(_noteBody)
            ? (_noteKeyboardOpen && _noteFocusField == 1 ? "|" : "Tap to write...")
            : (_noteKeyboardOpen && _noteFocusField == 1 ? _noteBody + "|" : _noteBody);
        fb.DrawWrappedText(pad + fb.Sc(14), ey + fb.Sc(26), bDisp, fb.TSc(14.5f), 0, String.IsNullOrEmpty(_noteBody) && !(_noteKeyboardOpen && _noteFocusField == 1) ? th.Ink2 : th.Ink, fw - fb.Sc(28), fb.Sc(21), 16);
        LiteUiPrimitives.AddHit(fb, hits, pad, ey, fw, bodyH, LiteAction.NotesFocusField, 1);

        if (_noteKeyboardOpen)
        {
            LiteUiPrimitives.DrawWp75Keyboard(fb, hits, th, fb.Height - navH - kbH, _ctx.Display.KeyboardLayer, LiteUiPrimitives.LangNames[_ctx.Display.LanguageIndex], suggestions: null, kbState: _ctx.Display.KeyboardInteraction);
        }
        else
        {
            ReadOnlySpan<LumuiAppBarItem> bar =
            [
                new LumuiAppBarItem(LumuiDesignTokens.Glyphs.Check, "Save", LiteAction.NotesSave),
                new LumuiAppBarItem(LumuiDesignTokens.Glyphs.Trash, "Delete", LiteAction.NotesDelete)
            ];
            LumuiChrome.DrawBottomAppBar(fb, hits, th, navH, bar);
        }

        if (_confirm is not null) LumuiChrome.DrawConfirmSheet(fb, hits, th, navH, _confirm);
    }

    public Boolean HandleAction(HitBox hit, Int32 tapX = 0, Int32 tapY = 0)
    {
        _ = tapX;
        _ = tapY;
        if (_confirm is not null)
        {
            if (hit.Action == LiteAction.ConfirmCancel) { _confirm = null; return true; }
            if (hit.Action == LiteAction.ConfirmAccept)
            {
                LumuiConfirmDialog d = _confirm;
                _confirm = null;
                if (d.ConfirmAction == LiteAction.NotesDelete)
                {
                    if (!String.IsNullOrEmpty(_activeNoteFile))
                    {
                        try { File.Delete(Path.Combine("/data/lumos/notes", _activeNoteFile)); } catch { }
                    }
                    _noteEditorOpen = false;
                    _noteKeyboardOpen = false;
                    LoadNotesIndex();
                }
                return true;
            }
            return true;
        }

        switch (hit.Action)
        {
            case LiteAction.PermJumpSettings:
                _ctx.System.RequestLaunchApp("settings:permissions");
                return true;
            case LiteAction.ToggleKeyboard:
                _noteKeyboardOpen = hit.Param != 0;
                return true;
            case LiteAction.NotesNew:
                _activeNoteFile = String.Empty; _noteTitle = String.Empty; _noteBody = String.Empty;
                _noteFocusField = 0; _noteEditorOpen = true; _noteKeyboardOpen = false;
                return true;
            case LiteAction.NotesOpen:
                if (hit.Param >= 0 && hit.Param < _notesList.Count)
                {
                    _activeNoteFile = _notesList[hit.Param].FileName;
                    try
                    {
                        String raw = File.ReadAllText(Path.Combine("/data/lumos/notes", _activeNoteFile), Encoding.UTF8);
                        Int32 nl = raw.IndexOf('\n');
                        _noteTitle = nl >= 0 ? raw[..nl] : raw;
                        _noteBody = nl >= 0 ? raw[(nl + 1)..] : String.Empty;
                    }
                    catch { _noteTitle = String.Empty; _noteBody = String.Empty; }
                    _noteEditorOpen = true; _noteKeyboardOpen = false;
                }
                return true;
            case LiteAction.NotesBack:
                SaveActiveNote(); _noteEditorOpen = false; _noteKeyboardOpen = false; LoadNotesIndex();
                return true;
            case LiteAction.NotesSave:
                SaveActiveNote(); _noteKeyboardOpen = false;
                return true;
            case LiteAction.NotesDelete:
                _confirm = new LumuiConfirmDialog("Delete note?", "This note will be permanently removed.", "Delete", LumuiDesignTokens.Glyphs.Trash, IsDanger: true, LiteAction.NotesDelete);
                return true;
            case LiteAction.NotesFocusField:
                _noteFocusField = hit.Param; _noteKeyboardOpen = true;
                return true;
            case LiteAction.KeyChar:
                if (_noteEditorOpen)
                {
                    Char ch = (Char)hit.Param;
                    if (_noteFocusField == 0) _noteTitle += ch;
                    else _noteBody += ch;
                }
                return true;
            case LiteAction.KeyBackspace:
                if (_noteEditorOpen)
                {
                    if (_noteFocusField == 0 && _noteTitle.Length > 0) _noteTitle = _noteTitle[..^1];
                    else if (_noteFocusField == 1 && _noteBody.Length > 0) _noteBody = _noteBody[..^1];
                }
                return true;
            case LiteAction.KeyEnter:
                if (_noteEditorOpen)
                {
                    if (_noteFocusField == 0) _noteFocusField = 1;
                    else _noteBody += "\n";
                }
                return true;
            default:
                return false;
        }
    }

    private void LoadNotesIndex()
    {
        _notesList.Clear();
        String dir = "/data/lumos/notes";
        try
        {
            Directory.CreateDirectory(dir);
            String[] files = Directory.GetFiles(dir, "*.txt");
            Array.Sort(files, (a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
            for (Int32 i = 0; i < files.Length; i++)
            {
                String raw = File.ReadAllText(files[i], Encoding.UTF8);
                String[] lines = raw.Split('\n');
                String title = lines.Length > 0 && !String.IsNullOrWhiteSpace(lines[0]) ? lines[0].Trim() : "Untitled";
                String prev = lines.Length > 1 ? lines[1].Trim() : String.Empty;
                String mod = File.GetLastWriteTime(files[i]).ToString("MMM d", CultureInfo.InvariantCulture);
                _notesList.Add((Path.GetFileName(files[i]), title, prev, mod));
            }
        }
        catch { }
    }

    private void SaveActiveNote()
    {
        if (String.IsNullOrWhiteSpace(_noteTitle) && String.IsNullOrWhiteSpace(_noteBody)) return;
        try
        {
            String dir = "/data/lumos/notes";
            Directory.CreateDirectory(dir);
            if (String.IsNullOrEmpty(_activeNoteFile)) _activeNoteFile = $"note-{DateTime.UtcNow:yyyyMMdd-HHmmss}.txt";
            String title = String.IsNullOrWhiteSpace(_noteTitle) ? "Untitled" : _noteTitle.Trim();
            File.WriteAllText(Path.Combine(dir, _activeNoteFile), $"{title}\n{_noteBody}");
            LumosTimelineStore.AppendEvent("notes", "Notes", title, String.IsNullOrWhiteSpace(_noteBody) ? "Saved" : _noteBody.Split('\n')[0].Trim());
        }
        catch { }
    }

    private static void DrawPermissionBlocked(FramebufferCanvas fb, List<HitBox> hits, LiteTheme th, Int32 pad, Int32 y, Int32 fw, String message)
    {
        fb.FillRect(pad, y, fw, fb.Sc(136), th.Surface);
        fb.FillRect(pad, y, fb.Sc(4), fb.Sc(136), th.Danger);
        fb.DrawGlyphCentered(pad + fb.Sc(26), y + fb.Sc(30), LumuiDesignTokens.Glyphs.Shield, fb.Sc(18), 3, th.Danger);
        fb.DrawText(pad + fb.Sc(48), y + fb.Sc(36), "Permission required", fb.Sc(16), 1, th.Ink, fw - fb.Sc(60));
        fb.DrawText(pad + fb.Sc(16), y + fb.Sc(66), message, fb.Sc(12.5f), 0, th.Ink2, fw - fb.Sc(32));
        LumuiChrome.DrawIconLabelButton(fb, hits, pad + fb.Sc(16), y + fb.Sc(84), fb.Sc(164), fb.Sc(38), th.Accent, 0, FramebufferCanvas.Hex(0xFFFFFF), LumuiDesignTokens.Glyphs.Gear, 3, "Permissions", LiteAction.PermJumpSettings);
    }

    public void Dispose() { }
}
