using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace EckTimer
{
    internal sealed class NotesWindow : Form
    {
        private readonly NotesEditor editor = new NotesEditor();
        private readonly Label shortcutHint = new Label
        {
            Text = "Strg+X fügt ein To-do-Kästchen ein.",
            Dock = DockStyle.Top,
            UseMnemonic = false
        };
        private readonly Action toggle;
        private Font editorFont;
        private Size preferredSize, gestureStartSize;
        private float layoutScale = 1f;
        private bool shortcutHintDismissed;

        public event EventHandler ShortcutHintDismissed;

        public NotesWindow(string text, Action<string> textChanged, Action toggle)
        {
            this.toggle = toggle;
            Text = "Notizen";
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.SizableToolWindow;
            ShowInTaskbar = false;
            MaximizeBox = MinimizeBox = false;
            MinimumSize = new Size(140, 90);
            Padding = new Padding(5);
            editor.Dock = DockStyle.Fill;
            editor.Text = text;
            editor.TextChanged += (sender, args) =>
            {
                DismissShortcutHint();
                textChanged(editor.Text);
            };
            editor.MouseDown += (sender, args) => DismissShortcutHint();
            editor.KeyDown += (sender, args) => DismissShortcutHint();
            shortcutHint.MouseDown += (sender, args) =>
            {
                DismissShortcutHint();
                editor.Focus();
            };
            Controls.Add(editor);
            Controls.Add(shortcutHint);
            ResizeText(Size);
            ArrangeShortcutHint();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        public void FocusEditor()
        {
            Activate();
            editor.Focus();
        }

        public void ApplyTheme(Color background, Color foreground, Color muted)
        {
            BackColor = background;
            editor.BackColor = background;
            editor.ForeColor = foreground;
            shortcutHint.ForeColor = muted;
        }

        public void SetLayoutScale(float scale)
        {
            if (layoutScale == scale) return;
            layoutScale = scale;
            Padding = new Padding((int)Math.Round(5 * scale));
            ResizeText(preferredSize.IsEmpty ? Size : preferredSize);
            ArrangeShortcutHint();
        }

        public void SetPreferredSize(Size size)
        {
            preferredSize = size;
            ResizeText(size);
        }

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        public int GetFittedHeight(int width)
        {
            if (Width != width) Width = width;
            const int getLineCount = 0xBA;
            int lines = Math.Max(3, SendMessage(editor.Handle, getLineCount, IntPtr.Zero, IntPtr.Zero).ToInt32());
            int lineHeight = (int)Math.Ceiling(editorFont.GetHeight(96 * layoutScale));
            int hintHeight = shortcutHintDismissed ? 0 : shortcutHint.Height;
            int frameHeight = Height - ClientSize.Height;
            int contentHeight = lines * lineHeight + (int)Math.Round(4 * layoutScale);
            return Math.Max(MinimumSize.Height, frameHeight + Padding.Vertical + hintHeight + contentHeight);
        }

        protected override void OnResizeBegin(EventArgs e)
        {
            gestureStartSize = Size;
            base.OnResizeBegin(e);
        }

        protected override void OnResizeEnd(EventArgs e)
        {
            gestureStartSize = Size.Empty;
            base.OnResizeEnd(e);
        }

        protected override void OnClientSizeChanged(EventArgs e)
        {
            base.OnClientSizeChanged(e);
            if (editor != null && !gestureStartSize.IsEmpty && Size != gestureStartSize) ResizeText(Size);
            if (shortcutHint != null) ArrangeShortcutHint();
        }

        private void ArrangeShortcutHint()
        {
            if (shortcutHintDismissed) return;
            int width = Math.Max(1, ClientSize.Width - Padding.Horizontal);
            int height = Math.Max(0, ClientSize.Height - Padding.Vertical);
            var size = TextRenderer.MeasureText(shortcutHint.Text, shortcutHint.Font, new Size(width, int.MaxValue), TextFormatFlags.WordBreak);
            shortcutHint.Height = Math.Min(height, size.Height + (int)Math.Round(4 * layoutScale));
        }

        private void DismissShortcutHint()
        {
            if (shortcutHintDismissed) return;
            shortcutHintDismissed = true;
            shortcutHint.Hide();
            var dismissed = ShortcutHintDismissed;
            if (dismissed != null) dismissed(this, EventArgs.Empty);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            DismissShortcutHint();
            base.OnMouseDown(e);
        }

        private void ResizeText(Size outerSize)
        {
            int width = Math.Max(1, outerSize.Width - (Width - ClientSize.Width));
            int height = Math.Max(1, outerSize.Height - (Height - ClientSize.Height));
            double area = width * (double)height / (layoutScale * layoutScale);
            double pixels = Math.Max(11, Math.Min(52, 16 * Math.Sqrt(area / (270 * 180))));
            float size = (float)Math.Round(pixels * layoutScale);
            if (editorFont != null && editorFont.Size == size) return;
            var previous = editorFont;
            editorFont = new Font("Segoe UI Symbol", size, FontStyle.Regular, GraphicsUnit.Pixel);
            editor.Font = editorFont;
            if (previous != null) previous.Dispose();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keys)
        {
            if (keys == (Keys.Control | Keys.N))
            {
                toggle();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keys);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                toggle();
            }
        }

        protected override void WndProc(ref Message m)
        {
            const int ncHitTest = 0x84, ncLeftButtonDown = 0xA1, ncRightButtonDown = 0xA4;
            if ((m.Msg == ncLeftButtonDown || m.Msg == ncRightButtonDown) && shortcutHint != null)
                DismissShortcutHint();
            base.WndProc(ref m);
            if (m.Msg != ncHitTest) return;

            int edge = m.Result.ToInt32();
            const int left = 10, right = 11, top = 12, topLeft = 13, topRight = 14, bottom = 15, bottomLeft = 16, bottomRight = 17;
            if (edge != left && edge != right && edge != top && edge != bottom) return;
            long coordinates = m.LParam.ToInt64();
            int x = (short)coordinates - Left, y = (short)(coordinates >> 16) - Top;
            int reach = (int)Math.Round(28 * layoutScale);
            int cornerWidth = Math.Min(reach, (Width - 6) / 2), cornerHeight = Math.Min(reach, (Height - 6) / 2);
            if (edge == left || edge == right)
            {
                if (y < cornerHeight) m.Result = (IntPtr)(edge == left ? topLeft : topRight);
                else if (y >= Height - cornerHeight) m.Result = (IntPtr)(edge == left ? bottomLeft : bottomRight);
            }
            else
            {
                if (x < cornerWidth) m.Result = (IntPtr)(edge == top ? topLeft : bottomLeft);
                else if (x >= Width - cornerWidth) m.Result = (IntPtr)(edge == top ? topRight : bottomRight);
            }
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing && editorFont != null) editorFont.Dispose();
        }

        private sealed class NotesEditor : RichTextBox
        {
            private const char UncheckedBox = '\u2610', CheckedBox = '\u2611';

            public NotesEditor()
            {
                AccessibleName = "Notizen";
                BorderStyle = BorderStyle.None;
                DetectUrls = false;
                ScrollBars = RichTextBoxScrollBars.Vertical;

                var commands = new ContextMenuStrip();
                commands.Items.Add(new ToolStripMenuItem("Kästchen einfügen", null, (sender, args) => InsertBox())
                {
                    ShortcutKeyDisplayString = "Strg+X"
                });
                commands.Items.Add(new ToolStripSeparator());
                commands.Items.Add("Ausschneiden", null, (sender, args) => Cut());
                commands.Items.Add("Kopieren", null, (sender, args) => Copy());
                commands.Items.Add("Einfügen", null, (sender, args) => PasteText());
                ContextMenuStrip = commands;
            }

            private void InsertBox()
            {
                Select(SelectionStart, 0);
                SelectedText = UncheckedBox + " ";
            }

            private void PasteText()
            {
                Paste(DataFormats.GetFormat(DataFormats.UnicodeText));
            }

            protected override bool ProcessCmdKey(ref Message msg, Keys keys)
            {
                if (keys == (Keys.Control | Keys.X))
                {
                    InsertBox();
                    return true;
                }
                if (keys == (Keys.Control | Keys.V) || keys == (Keys.Shift | Keys.Insert))
                {
                    PasteText();
                    return true;
                }
                return base.ProcessCmdKey(ref msg, keys);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left || e.Clicks != 1) return;
                string text = Text;
                int index = GetCharIndexFromPosition(e.Location);
                if (!ToggleBoxAt(text, index, e.Location)) ToggleBoxAt(text, index - 1, e.Location);
            }

            private bool ToggleBoxAt(string text, int index, Point point)
            {
                if (index < 0 || index >= text.Length || (text[index] != UncheckedBox && text[index] != CheckedBox))
                    return false;

                var start = GetPositionFromCharIndex(index);
                int width = TextRenderer.MeasureText(text[index].ToString(), Font, Size.Empty, TextFormatFlags.NoPadding).Width;
                var next = GetPositionFromCharIndex(index + 1);
                if (next.Y == start.Y && next.X > start.X) width = next.X - start.X;
                if (!new Rectangle(start, new Size(width, Font.Height)).Contains(point)) return false;

                Select(index, 1);
                SelectedText = (text[index] == UncheckedBox ? CheckedBox : UncheckedBox).ToString();
                return true;
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing && ContextMenuStrip != null) ContextMenuStrip.Dispose();
                base.Dispose(disposing);
            }
        }
    }
}
