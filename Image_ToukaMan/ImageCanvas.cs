using System.Drawing.Drawing2D;

namespace Image_ToukaMan
{
    internal sealed class ImageCanvas : Control
    {
        private readonly HScrollBar horizontalBar = new() { TabStop = false };
        private readonly VScrollBar verticalBar = new() { TabStop = false };
        private readonly Panel corner = new() { BackColor = SystemColors.Control };
        private Bitmap? image;
        private float zoom = 1f;
        private Color accentColor = Color.FromArgb(96, 96, 96);
        private TextureBrush? checkerBrush;
        private Rectangle selectionRectangle;
        private Rectangle brushPreviewBounds;
        private bool brushPreviewIsCircle;
        private Rectangle viewport;
        private Point scrollOffset;
        private bool updatingScrollBars;
        private bool panWithLeftButton;
        private Point panStart;
        private Point panStartOffset;
        private MouseButtons panButton;
        private Cursor? savedCursor;

        //-------------------------------------------------------------------------------
        // ビューポートとスクロールバーを初期化する処理
        //-------------------------------------------------------------------------------
        public ImageCanvas()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Controls.AddRange([horizontalBar, verticalBar, corner]);
            horizontalBar.ValueChanged += ScrollBar_ValueChanged;
            verticalBar.ValueChanged += ScrollBar_ValueChanged;
            horizontalBar.Scroll += ScrollBar_Scroll;
            verticalBar.Scroll += ScrollBar_Scroll;
            RebuildCheckerBrush();
            UpdateScrollBars();
        }

        public Bitmap? Image
        {
            get => image;
            set { image = value; UpdateScrollBars(); Invalidate(); }
        }

        public float Zoom
        {
            get => zoom;
            set => SetZoom(value, null);
        }

        public Color AccentColor
        {
            get => accentColor;
            set
            {
                if (accentColor == value) return;
                accentColor = value;
                RebuildCheckerBrush();
                Invalidate();
            }
        }

        public Rectangle SelectionRectangle
        {
            get => selectionRectangle;
            set { selectionRectangle = value; Invalidate(); }
        }

        //-------------------------------------------------------------------------------
        // 画像座標のブラシ外形範囲を保持し変更時に再描画する処理
        //-------------------------------------------------------------------------------
        public Rectangle BrushPreviewBounds
        {
            get => brushPreviewBounds;
            set
            {
                if (brushPreviewBounds == value) return;
                brushPreviewBounds = value;
                Invalidate();
            }
        }

        //-------------------------------------------------------------------------------
        // ブラシ外形の円形表示を切り替えて再描画する処理
        //-------------------------------------------------------------------------------
        public bool BrushPreviewIsCircle
        {
            get => brushPreviewIsCircle;
            set
            {
                if (brushPreviewIsCircle == value) return;
                brushPreviewIsCircle = value;
                Invalidate();
            }
        }

        public Point ScrollOffset
        {
            get => scrollOffset;
            set
            {
                scrollOffset = new Point(
                    Math.Clamp(value.X, 0, Math.Max(0, ScaledSize.Width - viewport.Width)),
                    Math.Clamp(value.Y, 0, Math.Max(0, ScaledSize.Height - viewport.Height)));
                updatingScrollBars = true;
                try
                {
                    horizontalBar.Value = scrollOffset.X;
                    verticalBar.Value = scrollOffset.Y;
                }
                finally { updatingScrollBars = false; }
                Invalidate();
            }
        }

        public bool PanWithLeftButton
        {
            get => panWithLeftButton;
            set
            {
                if (panWithLeftButton == value) return;
                EndPan();
                panWithLeftButton = value;
            }
        }

        public bool IsPanning { get; private set; }
        // パーセント倍率の浮動小数点誤差で端が1pxずれないよう計算精度を揃える。
        private double ZoomFactor => Math.Round((double)zoom, 6);
        private Size ScaledSize => image is null ? Size.Empty : new Size(
            Math.Max(1, (int)Math.Ceiling(image.Width * ZoomFactor)),
            Math.Max(1, (int)Math.Ceiling(image.Height * ZoomFactor)));

        //-------------------------------------------------------------------------------
        // 指定した画面座標の下にある画像上の点を基準に倍率を変更する処理
        //-------------------------------------------------------------------------------
        public void SetZoom(float zoom, Point? anchorClientPoint)
        {
            if (!float.IsFinite(zoom) || zoom <= 0) throw new ArgumentOutOfRangeException(nameof(zoom));
            var anchor = anchorClientPoint ?? new Point(viewport.Width / 2, viewport.Height / 2);
            var imageX = (anchor.X + (double)scrollOffset.X) / ZoomFactor;
            var imageY = (anchor.Y + (double)scrollOffset.Y) / ZoomFactor;
            this.zoom = zoom;
            UpdateScrollBars();
            ScrollOffset = new Point((int)Math.Round(imageX * ZoomFactor - anchor.X), (int)Math.Round(imageY * ZoomFactor - anchor.Y));
        }

        //-------------------------------------------------------------------------------
        // スクロール位置と倍率を使って画面座標を画像座標へ変換する処理
        //-------------------------------------------------------------------------------
        public Point ClientToImage(Point clientPoint)
        {
            return new Point((int)Math.Floor((clientPoint.X + (double)scrollOffset.X) / ZoomFactor),
                (int)Math.Floor((clientPoint.Y + (double)scrollOffset.Y) / ZoomFactor));
        }

        //-------------------------------------------------------------------------------
        // 一方のバー表示が他方に与える影響も含めて表示領域を決める処理
        //-------------------------------------------------------------------------------
        private void UpdateScrollBars()
        {
            if (horizontalBar is null || verticalBar is null || corner is null) return;
            var size = ScaledSize;
            var barWidth = SystemInformation.VerticalScrollBarWidth;
            var barHeight = SystemInformation.HorizontalScrollBarHeight;
            var needHorizontal = false;
            var needVertical = false;
            for (var i = 0; i < 3; i++)
            {
                needHorizontal = size.Width > Math.Max(0, ClientSize.Width - (needVertical ? barWidth : 0));
                needVertical = size.Height > Math.Max(0, ClientSize.Height - (needHorizontal ? barHeight : 0));
            }
            viewport = new Rectangle(0, 0, Math.Max(0, ClientSize.Width - (needVertical ? barWidth : 0)),
                Math.Max(0, ClientSize.Height - (needHorizontal ? barHeight : 0)));
            updatingScrollBars = true;
            try
            {
                horizontalBar.Visible = needHorizontal;
                verticalBar.Visible = needVertical;
                corner.Visible = needHorizontal && needVertical;
                horizontalBar.SetBounds(0, viewport.Height, viewport.Width, barHeight);
                verticalBar.SetBounds(viewport.Width, 0, barWidth, viewport.Height);
                corner.SetBounds(viewport.Width, viewport.Height, barWidth, barHeight);
                ConfigureScrollBar(horizontalBar, size.Width, viewport.Width);
                ConfigureScrollBar(verticalBar, size.Height, viewport.Height);
            }
            finally { updatingScrollBars = false; }
            ScrollOffset = scrollOffset;
        }

        //-------------------------------------------------------------------------------
        // スクロールバーの実効最大値とページ移動量を設定する処理
        //-------------------------------------------------------------------------------
        private static void ConfigureScrollBar(ScrollBar bar, int contentLength, int viewportLength)
        {
            bar.Minimum = 0;
            bar.Maximum = Math.Max(0, contentLength - viewportLength) + Math.Max(1, viewportLength) - 1;
            bar.LargeChange = Math.Max(1, viewportLength);
            bar.SmallChange = 32;
        }

        //-------------------------------------------------------------------------------
        // バーのつまみ操作をスクロール位置へ反映する処理
        //-------------------------------------------------------------------------------
        private void ScrollBar_Scroll(object? sender, ScrollEventArgs e)
        {
            if (updatingScrollBars) return;
            ScrollOffset = sender == horizontalBar ? new Point(e.NewValue, scrollOffset.Y) : new Point(scrollOffset.X, e.NewValue);
        }

        //-------------------------------------------------------------------------------
        // バーの値変更をスクロール位置へ反映する処理
        //-------------------------------------------------------------------------------
        private void ScrollBar_ValueChanged(object? sender, EventArgs e)
        {
            if (!updatingScrollBars) ScrollOffset = new Point(horizontalBar.Value, verticalBar.Value);
        }

        //-------------------------------------------------------------------------------
        // サイズ変更に合わせてスクロール範囲を更新する処理
        //-------------------------------------------------------------------------------
        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            UpdateScrollBars();
        }

        //-------------------------------------------------------------------------------
        // 画面に固定する16pxの市松模様ブラシをキャッシュする処理
        //-------------------------------------------------------------------------------
        private void RebuildCheckerBrush()
        {
            checkerBrush?.Dispose();
            using var tile = new Bitmap(32, 32);
            using var graphics = Graphics.FromImage(tile);
            graphics.Clear(ControlPaint.Light(accentColor, 0.1f));
            using var brush = new SolidBrush(accentColor);
            graphics.FillRectangle(brush, 16, 0, 16, 16);
            graphics.FillRectangle(brush, 0, 16, 16, 16);
            checkerBrush = new TextureBrush(tile, WrapMode.Tile);
        }

        //-------------------------------------------------------------------------------
        // 市松背景と画像の可視範囲、選択範囲とブラシの外形を描画する処理
        //-------------------------------------------------------------------------------
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var state = e.Graphics.Save();
            try
            {
                e.Graphics.SetClip(viewport, CombineMode.Intersect);
                if (checkerBrush is not null) e.Graphics.FillRectangle(checkerBrush, viewport);
                if (image is not null)
                {
                    var left = Math.Max(0, (int)Math.Floor(scrollOffset.X / ZoomFactor) - 1);
                    var top = Math.Max(0, (int)Math.Floor(scrollOffset.Y / ZoomFactor) - 1);
                    var right = Math.Min(image.Width, (int)Math.Ceiling((scrollOffset.X + (double)viewport.Width) / ZoomFactor) + 1);
                    var bottom = Math.Min(image.Height, (int)Math.Ceiling((scrollOffset.Y + (double)viewport.Height) / ZoomFactor) + 1);
                    e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                    e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
                    if (right > left && bottom > top)
                    {
                        var source = RectangleF.FromLTRB(left, top, right, bottom);
                        var destination = new RectangleF(left * zoom - scrollOffset.X, top * zoom - scrollOffset.Y, source.Width * zoom, source.Height * zoom);
                        e.Graphics.DrawImage(image, destination, source, GraphicsUnit.Pixel);
                    }
                    using var outline = new Pen(Color.FromArgb(120, 0, 0, 0));
                    e.Graphics.DrawRectangle(outline, -scrollOffset.X, -scrollOffset.Y, image.Width * zoom, image.Height * zoom);
                }
                if (!selectionRectangle.IsEmpty)
                {
                    var rect = new Rectangle((int)Math.Round(selectionRectangle.X * zoom) - scrollOffset.X,
                        (int)Math.Round(selectionRectangle.Y * zoom) - scrollOffset.Y,
                        Math.Max(1, (int)Math.Round(selectionRectangle.Width * zoom)),
                        Math.Max(1, (int)Math.Round(selectionRectangle.Height * zoom)));
                    using var fill = new SolidBrush(Color.FromArgb(70, Color.DeepSkyBlue));
                    using var border = new Pen(Color.DeepSkyBlue, 1) { DashStyle = DashStyle.Dash };
                    e.Graphics.FillRectangle(fill, rect);
                    e.Graphics.DrawRectangle(border, rect);
                }
                if (image is not null && !brushPreviewBounds.IsEmpty)
                {
                    var rect = new RectangleF((float)(brushPreviewBounds.X * ZoomFactor - scrollOffset.X),
                        (float)(brushPreviewBounds.Y * ZoomFactor - scrollOffset.Y),
                        (float)(brushPreviewBounds.Width * ZoomFactor), (float)(brushPreviewBounds.Height * ZoomFactor));
                    using var white = new Pen(Color.White, 1);
                    using var black = new Pen(Color.Black, 1) { DashStyle = DashStyle.Dash };
                    if (brushPreviewIsCircle)
                    {
                        e.Graphics.DrawEllipse(white, rect);
                        e.Graphics.DrawEllipse(black, rect);
                    }
                    else
                    {
                        e.Graphics.DrawRectangle(white, rect.X, rect.Y, rect.Width, rect.Height);
                        e.Graphics.DrawRectangle(black, rect.X, rect.Y, rect.Width, rect.Height);
                    }
                }
            }
            finally { e.Graphics.Restore(state); }
        }

        //-------------------------------------------------------------------------------
        // ホイールで縦または横へ移動し、Ctrl時はフォームへズームを任せる処理
        //-------------------------------------------------------------------------------
        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (!ModifierKeys.HasFlag(Keys.Control))
            {
                var distance = (int)Math.Round(e.Delta * 96d / 120d);
                ScrollOffset = ModifierKeys.HasFlag(Keys.Shift)
                    ? new Point(scrollOffset.X - distance, scrollOffset.Y)
                    : new Point(scrollOffset.X, scrollOffset.Y - distance);
            }
            base.OnMouseWheel(e);

            // 親コントロールへ同じホイール操作が転送されて二重に処理されるのを防ぐ
            if (e is HandledMouseEventArgs handled) handled.Handled = true;
        }

        //-------------------------------------------------------------------------------
        // モードに応じたボタンでパンを開始してマウスをキャプチャする処理
        //-------------------------------------------------------------------------------
        protected override void OnMouseDown(MouseEventArgs e)
        {
            Focus();
            if (image is not null && viewport.Contains(e.Location) && !IsPanning &&
                e.Button == (PanWithLeftButton ? MouseButtons.Left : MouseButtons.Middle))
            {
                panStart = e.Location;
                panStartOffset = scrollOffset;
                panButton = e.Button;
                savedCursor = Cursor;
                IsPanning = true;
                Capture = true;
                Cursor = Cursors.SizeAll;
            }
            base.OnMouseDown(e);
        }

        //-------------------------------------------------------------------------------
        // ドラッグ量と逆向きにスクロールして掴んだ位置を追従させる処理
        //-------------------------------------------------------------------------------
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (IsPanning) ScrollOffset = new Point(panStartOffset.X - (e.X - panStart.X), panStartOffset.Y - (e.Y - panStart.Y));
            base.OnMouseMove(e);
        }

        //-------------------------------------------------------------------------------
        // 編集側へパン状態を伝えてからボタン解放でパンを終了する処理
        //-------------------------------------------------------------------------------
        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (IsPanning && e.Button == panButton) EndPan();
        }

        //-------------------------------------------------------------------------------
        // キャプチャ喪失時にパン状態とカーソルを復元する処理
        //-------------------------------------------------------------------------------
        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            if (!Capture) EndPan();
            base.OnMouseCaptureChanged(e);
        }

        //-------------------------------------------------------------------------------
        // パンを終了し、開始前のカーソルへ戻す処理
        //-------------------------------------------------------------------------------
        private void EndPan()
        {
            if (!IsPanning) return;
            IsPanning = false;
            Cursor = savedCursor ?? Cursors.Default;
            Capture = false;
        }

        //-------------------------------------------------------------------------------
        // キャッシュした市松模様の描画リソースを破棄する処理
        //-------------------------------------------------------------------------------
        protected override void Dispose(bool disposing)
        {
            if (disposing) checkerBrush?.Dispose();
            base.Dispose(disposing);
        }
    }
}
