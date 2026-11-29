using System;
using System.Drawing;
using System.Windows.Forms;

namespace EckTimer
{
    internal sealed class NotesWindow : Form
    {
        private readonly NotesEditor editor = new NotesEditor();
        private readonly Action toggle;
        private Font editorFont;
        private float layoutScale = 1f;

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
            editor.TextChanged += (sender, args) => textChanged(editor.Text);
            Controls.Add(editor);
            ResizeText();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        public void FocusEditor()
        {
            Activate();
            editor.Focus();
        }

        public void ApplyTheme(Color background, Color foreground)
        {
            BackColor = background;
            editor.BackColor = background;
            editor.ForeColor = foreground;
        }

        public void SetLayoutScale(float scale)
        {
            if (layoutScale == scale) return;
            layoutScale = scale;
            Padding = new Padding((int)Math.Round(5 * scale));
            ResizeText();
        }

        protected override void OnClientSizeChanged(EventArgs e)
        {
            base.OnClientSizeChanged(e);
            if (editor != null) ResizeText();
        }

        private void ResizeText()
        {
            double area = ClientSize.Width * (double)ClientSize.Height / (layoutScale * layoutScale);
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
            base.WndProc(ref m);
            const int ncHitTest = 0x84, caption = 2, client = 1;
            if (m.Msg == ncHitTest && m.Result == (IntPtr)caption) m.Result = (IntPtr)client;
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
