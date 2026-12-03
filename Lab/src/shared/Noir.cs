using System.Runtime.InteropServices;

namespace LineCameraLab;

/// <summary>
/// The dark noir theme of HUMAN FILM VISION NOTES (docs/assets/noir.css): black and greys, square corners, white
/// "title cards" with black text for headings, buttons that invert to white on hover.
/// </summary>
public static class Noir
{
    public static readonly Color Bg = ColorTranslator.FromHtml("#0b0b0b");
    public static readonly Color Panel = ColorTranslator.FromHtml("#121212");
    public static readonly Color Black = Color.Black;
    public static readonly Color Line = ColorTranslator.FromHtml("#242424");
    public static readonly Color LineStrong = ColorTranslator.FromHtml("#3a3a3a");
    public static readonly Color Text = ColorTranslator.FromHtml("#cfcfcf");
    public static readonly Color Muted = ColorTranslator.FromHtml("#858585");
    public static readonly Color Faint = ColorTranslator.FromHtml("#4d4d4d");     // the values of an option not chosen
    public static readonly Color Head = Color.White;
    public static readonly Color Paper = ColorTranslator.FromHtml("#f0f0f0");

    // the docs use Google Sans, which Windows does not have; its CSS falls back to Segoe UI
    public static readonly Font Body = new("Segoe UI", 9f);
    public static readonly Font Small = new("Segoe UI", 8.25f);
    public static readonly Font Bold = new("Segoe UI Semibold", 9f);

    /// <summary>A heading as the docs' card-head: a white strip, black capitals.</summary>
    public static Label CardHead(string text, int width) => new()
    {
        Text = text.ToUpperInvariant(),
        AutoSize = false,
        Size = new Size(width, 24),
        Font = Bold,
        BackColor = Paper,
        ForeColor = Black,
        TextAlign = ContentAlignment.MiddleLeft,
        Padding = new Padding(8, 0, 0, 0),
        Margin = new Padding(0, 14, 0, 6),
    };

    /// <summary>Colours every control under `root` for the theme (headings made by CardHead keep theirs).</summary>
    public static void Apply(Control root)
    {
        foreach (Control c in root.Controls)
        {
            if (c is ListView or ListBox || c is ScrollableControl { AutoScroll: true }) DarkScrollBars(c);
            switch (c)
            {
                case NoirNumber:
                    continue;                                                   // paints itself, its box too
                case Label l when l.BackColor == Paper:
                    break;
                case Label l:
                    l.BackColor = Color.Transparent;
                    if (l.ForeColor == SystemColors.ControlText) l.ForeColor = Text;
                    break;
                case Button b:
                    StyleButton(b);
                    break;
                case RadioButton r:
                    r.FlatStyle = FlatStyle.Flat;
                    r.ForeColor = Text;
                    r.BackColor = Color.Transparent;
                    break;
                case CheckBox k:
                    k.FlatStyle = FlatStyle.Flat;
                    k.ForeColor = Text;
                    break;
                case NumericUpDown n:
                    n.BackColor = Black;
                    n.ForeColor = Head;
                    n.BorderStyle = BorderStyle.FixedSingle;
                    break;
                case TextBox t:
                    t.BackColor = Black;
                    t.ForeColor = Head;
                    t.BorderStyle = BorderStyle.FixedSingle;
                    break;
            }
            Apply(c);
        }
    }

    private static void StyleButton(Button b)
    {
        b.FlatStyle = FlatStyle.Flat;
        b.BackColor = Black;
        b.ForeColor = Head;
        b.Font = Bold;
        b.FlatAppearance.BorderColor = LineStrong;
        b.FlatAppearance.BorderSize = 1;
        b.FlatAppearance.MouseOverBackColor = Head;                   // inverts on hover, as the docs' buttons
        b.FlatAppearance.MouseDownBackColor = Paper;
        b.MouseEnter += (_, _) => b.ForeColor = Black;
        b.MouseLeave += (_, _) => b.ForeColor = Head;
    }

    private const int LvmGetHeader = 0x101F;                          // LVM_GETHEADER

    [DllImport("user32.dll")]
    private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wparam, IntPtr lparam);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string? subAppName, string? subIdList);

    /// <summary>The control's scroll bars in Windows' dark theme: thin and dark, wider only under the mouse (Windows 11;
    /// nothing changes where the theme is missing).</summary>
    public static void DarkScrollBars(Control c)
    {
        void Set()
        {
            try
            {
                SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
                // a list view's column header too: the part over the scroll bar, past every column, is the theme's
                if (c is ListView && SendMessage(c.Handle, LvmGetHeader, IntPtr.Zero, IntPtr.Zero) is var header && header != IntPtr.Zero)
                    SetWindowTheme(header, "DarkMode_ItemsView", null);
            }
            catch (DllNotFoundException) { }
            catch (EntryPointNotFoundException) { }
        }
        if (c.IsHandleCreated) Set();
        else c.HandleCreated += (_, _) => Set();
    }

    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    /// <summary>A dark title bar (Windows 10 2004 and later); nothing happens where it is not supported.</summary>
    public static void DarkTitleBar(IntPtr hwnd)
    {
        int on = 1;
        try { DwmSetWindowAttribute(hwnd, 20, ref on, sizeof(int)); }                 // DWMWA_USE_IMMERSIVE_DARK_MODE
        catch (DllNotFoundException) { }
    }
}
