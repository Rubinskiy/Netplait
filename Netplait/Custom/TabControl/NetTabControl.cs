using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Drawing;
using System.Windows.Forms;

namespace Netplait.Custom
{
    public class NetTabControl : TabControl
    {
        public NetTabControl()
        {
            this.DoubleBuffered = this.ResizeRedraw = true;
            base.SetStyle(ControlStyles.DoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
            this.DrawMode = TabDrawMode.OwnerDrawFixed;

            base.DragOver += tb_DragOver;
            base.DrawItem += tb_DrawItem;
            base.MouseMove += tb_MouseMove;
            base.MouseDown += tb_MouseDown;
            base.MouseLeave += tb_MouseLeave;
        }

        public event EventHandler CloseButtonClicked;

        private const int WS_EX_COMPOSITED = 0x02000000;
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= WS_EX_COMPOSITED;
                return cp;
            }
        }

        private int hoveredIndex = -1;
        private int closeButtonHoveredIndex = -1;
        private void tb_MouseLeave(object sender, EventArgs e)
        {
            if (hoveredIndex >= 0 && hoveredIndex < base.TabCount)
            {
                base.Invalidate(base.GetTabRect(hoveredIndex));
            }
            hoveredIndex = -1;

            if (closeButtonHoveredIndex >= 0 && closeButtonHoveredIndex < base.TabCount)
            {
                base.Invalidate(base.GetTabRect(closeButtonHoveredIndex));
            }
            closeButtonHoveredIndex = -1;
        }

        private void tb_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= base.TabCount) return;

            TabPage tab = base.TabPages[e.Index];
            Rectangle bounds = e.Bounds;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            using (Brush background = new SolidBrush(selected ? SystemColors.Window : SystemColors.Control))
                e.Graphics.FillRectangle(background, bounds);

            Rectangle closeBounds = GetCloseButtonBounds(bounds);
            int textLeft = bounds.Left + 6;
            Rectangle textBounds = Rectangle.FromLTRB(textLeft, bounds.Top, Math.Max(textLeft, closeBounds.Left - 3), bounds.Bottom);

            if (base.ImageList != null)
            {
                int imageIndex = tab.ImageIndex;
                if (imageIndex < 0 && !String.IsNullOrEmpty(tab.ImageKey))
                    imageIndex = base.ImageList.Images.IndexOfKey(tab.ImageKey);

                if (imageIndex >= 0 && imageIndex < base.ImageList.Images.Count)
                {
                    int imageY = bounds.Top + (bounds.Height - base.ImageList.ImageSize.Height) / 2;
                    base.ImageList.Draw(e.Graphics, textBounds.Left, imageY, imageIndex);
                    textBounds.X += base.ImageList.ImageSize.Width + 4;
                }
            }

            TextRenderer.DrawText(e.Graphics, tab.Text, base.Font, textBounds, SystemColors.ControlText,
                TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

            if (closeButtonHoveredIndex == e.Index)
            {
                using (Brush hoverBackground = new SolidBrush(Color.FromArgb(232, 17, 35)))
                    e.Graphics.FillRectangle(hoverBackground, closeBounds);
            }

            int glyphPadding = 4;
            Color glyphColor = closeButtonHoveredIndex == e.Index ? Color.White : SystemColors.ControlText;
            using (Pen glyphPen = new Pen(glyphColor, 1.5f))
            {
                e.Graphics.DrawLine(glyphPen, closeBounds.Left + glyphPadding, closeBounds.Top + glyphPadding,
                    closeBounds.Right - glyphPadding, closeBounds.Bottom - glyphPadding);
                e.Graphics.DrawLine(glyphPen, closeBounds.Right - glyphPadding, closeBounds.Top + glyphPadding,
                    closeBounds.Left + glyphPadding, closeBounds.Bottom - glyphPadding);
            }
        }

        private Point DragStartPosition = Point.Empty;
        private void tb_DragOver(object sender, DragEventArgs e)
        {
            TabPage hover_Tab = HoverTab();
            if (hover_Tab == null)
                e.Effect = DragDropEffects.None;
            else
            {
                if (e.Data.GetDataPresent(typeof(TabPage)))
                {
                    e.Effect = DragDropEffects.Move;
                    TabPage drag_tab = (TabPage)e.Data.GetData(typeof(TabPage));

                    if (hover_Tab == drag_tab) return;

                    Rectangle TabRect = base.GetTabRect(base.TabPages.IndexOf(hover_Tab));
                    TabRect.Inflate(-3, -3);
                    if (TabRect.Contains(base.PointToClient(new Point(e.X, e.Y))))
                    {
                        SwapTabPages(drag_tab, hover_Tab);
                        base.SelectedTab = drag_tab;
                    }
                }
            }
        }

        private void tb_MouseMove(object sender, MouseEventArgs e)
        {
            int closeIndex = GetTabIndexAt(e.Location);
            if (closeIndex < 0 || !GetCloseButtonBounds(base.GetTabRect(closeIndex)).Contains(e.Location))
                closeIndex = -1;

            if (closeButtonHoveredIndex != closeIndex)
            {
                if (closeButtonHoveredIndex >= 0 && closeButtonHoveredIndex < base.TabCount)
                    base.Invalidate(base.GetTabRect(closeButtonHoveredIndex));
                closeButtonHoveredIndex = closeIndex;
                if (closeButtonHoveredIndex >= 0)
                    base.Invalidate(base.GetTabRect(closeButtonHoveredIndex));
            }

            if (e.Button != MouseButtons.Left) return;

            if (closeIndex >= 0) return;

            Rectangle r = new Rectangle(DragStartPosition, Size.Empty);
            r.Inflate(SystemInformation.DragSize);

            TabPage tp = HoverTab();

            if (tp != null)
            {
                if (!r.Contains(e.X, e.Y))
                    base.DoDragDrop(tp, DragDropEffects.All);
            }
            DragStartPosition = Point.Empty;
        }

        private void tb_MouseDown(object sender, MouseEventArgs e)
        {
            int index = GetTabIndexAt(e.Location);
            if (e.Button == MouseButtons.Left && index >= 0 &&
                GetCloseButtonBounds(base.GetTabRect(index)).Contains(e.Location))
            {
                DragStartPosition = Point.Empty;
                base.SelectedIndex = index;
                EventHandler handler = CloseButtonClicked;
                if (handler != null) handler(this, EventArgs.Empty);
                return;
            }

            DragStartPosition = new Point(e.X, e.Y);
        }

        private int GetTabIndexAt(Point point)
        {
            for (int index = 0; index < base.TabCount; index++)
            {
                if (base.GetTabRect(index).Contains(point))
                    return index;
            }
            return -1;
        }

        private Rectangle GetCloseButtonBounds(Rectangle tabBounds)
        {
            const int buttonSize = 16;
            return new Rectangle(tabBounds.Right - buttonSize - 4,
                tabBounds.Top + (tabBounds.Height - buttonSize) / 2, buttonSize, buttonSize);
        }

        private TabPage HoverTab()
        {
            for (int index = 0; index <= base.TabCount - 1; index++)
            {
                if (base.GetTabRect(index).Contains(base.PointToClient(Cursor.Position)))
                    return base.TabPages[index];
            }
            return null;
        }

        private void SwapTabPages(TabPage tp1, TabPage tp2)
        {
            int Index1 = base.TabPages.IndexOf(tp1);
            int Index2 = base.TabPages.IndexOf(tp2);
            base.TabPages[Index1] = tp2;
            base.TabPages[Index2] = tp1;
        }
    }
}
