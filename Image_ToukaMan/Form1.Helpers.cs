using System.Drawing.Imaging;

namespace Image_ToukaMan
{
    public partial class Form1
    {
        //-------------------------------------------------------------------------------
        // クリックした点と同じ色がつながっている範囲を透過する処理
        //-------------------------------------------------------------------------------
        private void FloodFill(Point startPoint, int targetAlpha)
        {
            if (currentBitmap is null)
            {
                return;
            }

            if (ShouldIgnoreTransparentClick(startPoint, targetAlpha))
            {
                statusLabel.Text = "透明部分のクリックは透過対象にしません。";
                return;
            }

            BeginImageChange();
            ImageProcessor.FloodFill(currentBitmap, startPoint, targetAlpha, Tolerance);
            RefreshCanvas();
        }

        //-------------------------------------------------------------------------------
        // 主線の線抜けを保護しながらクリック範囲を透過する処理
        //-------------------------------------------------------------------------------
        private void ProtectedFloodFill(Point startPoint, int targetAlpha)
        {
            if (currentBitmap is null)
            {
                return;
            }

            if (ShouldIgnoreTransparentClick(startPoint, targetAlpha))
            {
                statusLabel.Text = "透明部分のクリックは透過対象にしません。";
                return;
            }

            BeginImageChange();
            ImageProcessor.ProtectedFloodFill(currentBitmap, startPoint, targetAlpha, Tolerance);
            RefreshCanvas();
        }

        //-------------------------------------------------------------------------------
        // クリックした点と同じ色の全ピクセルを透過する処理
        //-------------------------------------------------------------------------------
        private void ApplyColorSelection(Point point, int targetAlpha)
        {
            if (currentBitmap is null)
            {
                return;
            }

            if (ShouldIgnoreTransparentClick(point, targetAlpha))
            {
                statusLabel.Text = "透明部分のクリックは透過対象にしません。";
                return;
            }

            BeginImageChange();
            ImageProcessor.ApplyColorSelection(currentBitmap, currentBitmap.GetPixel(point.X, point.Y), targetAlpha, Tolerance);
            RefreshCanvas();
        }

        //-------------------------------------------------------------------------------
        // 指定した四角形の範囲を透過する処理
        //-------------------------------------------------------------------------------
        private void ApplyRectangle(Rectangle rect, int targetAlpha)
        {
            if (currentBitmap is null)
            {
                return;
            }

            BeginImageChange();
            ImageProcessor.ApplyRectangle(currentBitmap, rect, targetAlpha);
            RefreshCanvas();
        }

        //-------------------------------------------------------------------------------
        // 消しゴムの前回位置から今回位置までを補間して透過する処理
        //-------------------------------------------------------------------------------
        private void ApplyBrush(Point point, int targetAlpha)
        {
            if (currentBitmap is null)
            {
                return;
            }

            ImageProcessor.ApplyBrushLine(currentBitmap, previousEraserPoint, point, (int)eraserSizeInput.Value,
                eraserShapeComboBox.SelectedIndex == 1 ? BrushShape.Circle : BrushShape.Square, targetAlpha);
            previousEraserPoint = point;
            RefreshCanvas();
        }

        //-------------------------------------------------------------------------------
        // 透明部分のふちに残った半端なピクセルをなじませる処理
        //-------------------------------------------------------------------------------
        private void FinishEdges()
        {
            if (currentBitmap is null)
            {
                return;
            }

            BeginImageChange();
            ImageProcessor.FinishEdges(currentBitmap);
            RefreshCanvas();
        }

        //-------------------------------------------------------------------------------
        // 履歴を保存して画像を回転または反転する処理
        //-------------------------------------------------------------------------------
        private void ApplyTransform(RotateFlipType type)
        {
            if (currentBitmap is null)
            {
                return;
            }

            BeginImageChange();
            ClearSelection();
            canvas.BrushPreviewBounds = Rectangle.Empty;
            currentBitmap.RotateFlip(type);
            RefreshCanvas();
        }

        //-------------------------------------------------------------------------------
        // 選択された倍率をキャンバスへ反映する処理
        //-------------------------------------------------------------------------------
        private void ApplyZoomSelection()
        {
            SetZoomPercent(GetSelectedZoomPercent(), true);
        }

        //-------------------------------------------------------------------------------
        // 選択した背景色をキャンバスへ設定する処理
        //-------------------------------------------------------------------------------
        private void ApplyBackgroundSelection()
        {
            canvas.AccentColor = backgroundComboBox.SelectedItem?.ToString() switch
            {
                "緑" => Color.FromArgb(52, 102, 64),
                "黒" => Color.FromArgb(42, 42, 42),
                "白" => Color.FromArgb(170, 170, 170),
                _ => Color.FromArgb(96, 96, 96)
            };
        }

        //-------------------------------------------------------------------------------
        // 倍率の入力を解析してパーセント値を取得する処理
        //-------------------------------------------------------------------------------
        private int GetSelectedZoomPercent()
        {
            var text = zoomComboBox.Text;
            if (string.IsNullOrWhiteSpace(text))
            {
                return currentZoomPercent;
            }

            return int.TryParse(text.Replace("%", string.Empty).Trim(), out var value) ? value : currentZoomPercent;
        }

        //-------------------------------------------------------------------------------
        // 倍率を範囲内に補正し指定の位置を基準にズームする処理
        //-------------------------------------------------------------------------------
        private void SetZoomPercent(int zoomPercent, bool snapToPreset, Point? anchor = null)
        {
            var normalized = Math.Clamp(zoomPercent, 20, 400);
            currentZoomPercent = normalized;

            float zoom;
            if (snapToPreset && zoomTable.TryGetValue(normalized, out var presetZoom))
            {
                zoom = presetZoom;
            }
            else
            {
                zoom = normalized / 100f;
            }

            canvas.SetZoom(zoom, anchor);
            zoomComboBox.Text = $"{normalized}%";
        }

        //-------------------------------------------------------------------------------
        // 選択範囲を保持して画像とUIを更新し、指定時に表示位置を先頭へ戻す処理
        //-------------------------------------------------------------------------------
        private void RefreshCanvas(bool preserveScroll = true)
        {
            canvas.Image = currentBitmap;
            canvas.SelectionRectangle = selectedRegion;
            if (currentBitmap is null) canvas.BrushPreviewBounds = Rectangle.Empty;
            if (!preserveScroll) canvas.ScrollOffset = Point.Empty;
            UpdateWindowTitle();
            UpdateUiState();
            canvas.Invalidate();
        }

        //-------------------------------------------------------------------------------
        // ファイル名と変更状態をウィンドウタイトルへ表示する処理
        //-------------------------------------------------------------------------------
        private void UpdateWindowTitle()
        {
            var name = string.IsNullOrWhiteSpace(currentFilePath) ? "無題" : Path.GetFileName(currentFilePath);
            Text = $"{name}{(isDirty ? "*" : string.Empty)} - Ninja_Gecho";
        }

        //-------------------------------------------------------------------------------
        // 画像と履歴の有無に応じて操作の有効状態を更新する処理
        //-------------------------------------------------------------------------------
        private void UpdateUiState()
        {
            var hasImage = currentBitmap is not null;
            var hasClipboardImage = Clipboard.ContainsImage() || Clipboard.GetDataObject()?.GetDataPresent("PNG") == true;
            saveMenuItem.Enabled = hasImage;
            saveAsMenuItem.Enabled = hasImage;
            copyMenuItem.Enabled = hasImage;
            finishMenuItem.Enabled = hasImage;
            saveCurrentZoomMenuItem.Enabled = hasImage;
            undoMenuItem.Enabled = undoHistory.Count > 0;
            redoMenuItem.Enabled = redoHistory.Count > 0;
            pasteMenuItem.Enabled = hasClipboardImage;
            saveButton.Enabled = hasImage;
            pasteButton.Enabled = hasClipboardImage;
            undoButton.Enabled = undoHistory.Count > 0;
            redoButton.Enabled = redoHistory.Count > 0;
            finishButton.Enabled = hasImage;
            fillModeButton.Enabled = hasImage;
            protectedFillModeButton.Enabled = hasImage;
            rectangleModeButton.Enabled = hasImage;
            colorModeButton.Enabled = hasImage;
            eraserModeButton.Enabled = hasImage;
            panModeButton.Enabled = hasImage;
            panModeMenuItem.Enabled = hasImage;
        }

        //-------------------------------------------------------------------------------
        // 画像座標と画素情報をステータス欄へ表示する処理
        //-------------------------------------------------------------------------------
        private void UpdateStatusText(Point? imagePoint)
        {
            if (currentBitmap is null)
            {
                statusLabel.Text = "画像を開くか貼り付けてください。";
                return;
            }

            if (imagePoint is null || !IsInsideImage(imagePoint.Value))
            {
                statusLabel.Text = $"{currentBitmap.Width} x {currentBitmap.Height}";
                return;
            }

            var color = currentBitmap.GetPixel(imagePoint.Value.X, imagePoint.Value.Y);
            statusLabel.Text = $"({imagePoint.Value.X},{imagePoint.Value.Y}) A={color.A} RGB=({color.R},{color.G},{color.B})";
        }

        //-------------------------------------------------------------------------------
        // 未保存の編集を破棄してよいか確認する処理（終了時と画像の開き直し時で文言を分ける）
        // 戻り値: true のとき操作を中止する
        //-------------------------------------------------------------------------------
        private bool ConfirmDiscardChanges(bool closing = false)
        {
            if (!isDirty || currentBitmap is null)
            {
                return false;
            }

            var message = closing
                ? "未保存の変更があります。破棄して終了しますか？"
                : "未保存の変更があります。破棄して新しい画像を開きますか？";
            return MessageBox.Show(this, message, "確認", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes;
        }

        //-------------------------------------------------------------------------------
        // 操作方法とCLIの案内を表示する処理
        //-------------------------------------------------------------------------------
        private void ShowHelpMessage()
        {
            var text =
                "左クリックで透過または半透明化します。\r\n" +
                "塗りつぶしは連続領域、色選択は同色全体、消しゴムはドラッグ対応です。\r\n" +
                "四角形はドラッグで範囲を置き、右クリックから「透過する / 不透明に戻す / 切り抜く / 画像として保存 / コピー」を選べます(Delete で透過、Esc で解除)。\r\n" +
                "消しゴムは Shift を押しながら使うと不透明(255)へ戻せます。形とサイズは「表示 > 消しゴム設定」で変更できます。\r\n" +
                "Ctrl+マウスホイールで拡大率を変更できます。\r\n" +
                "拡大時はマウスホイールの押し込みドラッグ、または移動モードの左ドラッグで表示位置を移動できます。\r\n" +
                "画像をウィンドウへドロップすると編集用に開きます。\r\n" +
                "メニューの「画像変換」を押してから画像やフォルダをドロップすると、PNG / JPEG / BMP への一括変換ができます。\r\n" +
                "コマンドラインからも操作できます（Ninja_Gecho.exe --help）。";

            MessageBox.Show(this, text, "使い方", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        //-------------------------------------------------------------------------------
        // 画像座標が画像の範囲内か判定する処理
        //-------------------------------------------------------------------------------
        private bool IsInsideImage(Point point)
        {
            return currentBitmap is not null &&
                   point.X >= 0 &&
                   point.Y >= 0 &&
                   point.X < currentBitmap.Width &&
                   point.Y < currentBitmap.Height;
        }

        //-------------------------------------------------------------------------------
        // 透明部分のクリックでRGBだけが一致する別領域を巻き込まないよう判定する処理
        //-------------------------------------------------------------------------------
        private bool ShouldIgnoreTransparentClick(Point point, int targetAlpha)
        {
            return currentBitmap is not null &&
                   targetAlpha != 255 &&
                   IsInsideImage(point) &&
                   currentBitmap.GetPixel(point.X, point.Y).A == 0;
        }

        //-------------------------------------------------------------------------------
        // ドラッグ座標を画像の範囲内へ補正する処理
        //-------------------------------------------------------------------------------
        private Point ClampToImage(Point point)
        {
            if (currentBitmap is null)
            {
                return point;
            }

            return new Point(
                Math.Clamp(point.X, 0, currentBitmap.Width - 1),
                Math.Clamp(point.Y, 0, currentBitmap.Height - 1));
        }

        //-------------------------------------------------------------------------------
        // 開始点と終了点から選択矩形を作る処理
        //-------------------------------------------------------------------------------
        private static Rectangle CreateRectangle(Point start, Point end)
        {
            var left = Math.Min(start.X, end.X);
            var top = Math.Min(start.Y, end.Y);
            var right = Math.Max(start.X, end.X) + 1;
            var bottom = Math.Max(start.Y, end.Y) + 1;
            return Rectangle.FromLTRB(left, top, right, bottom);
        }

        //-------------------------------------------------------------------------------
        // PNGデータを含めて透過画像をクリップボードへコピーする処理
        //-------------------------------------------------------------------------------
        private void CopyBitmapWithTransparencyToClipboard(Bitmap source)
        {
            var bitmapCopy = ImageProcessor.CloneBitmap(source);
            using var pngStream = new MemoryStream();
            bitmapCopy.Save(pngStream, ImageFormat.Png);
            pngStream.Position = 0;

            var dataObject = new DataObject();
            dataObject.SetData("PNG", false, pngStream);
            dataObject.SetImage(bitmapCopy);
            Clipboard.SetDataObject(dataObject, true);
        }

        //-------------------------------------------------------------------------------
        // クリップボードから透過を維持した画像を取得する処理
        //-------------------------------------------------------------------------------
        private Bitmap? GetBitmapFromClipboardPreservingTransparency()
        {
            IDataObject? dataObject;

            try
            {
                dataObject = Clipboard.GetDataObject();
            }
            catch
            {
                return null;
            }

            if (dataObject?.GetDataPresent("PNG") == true &&
                dataObject.GetData("PNG") is Stream pngStream)
            {
                using var buffer = new MemoryStream();
                pngStream.Position = 0;
                pngStream.CopyTo(buffer);
                buffer.Position = 0;
                using var image = Image.FromStream(buffer);
                return ImageProcessor.CloneBitmap(image);
            }

            if (dataObject?.GetDataPresent(DataFormats.Bitmap) == true &&
                dataObject.GetData(DataFormats.Bitmap) is Image imageFromClipboard)
            {
                return ImageProcessor.CloneBitmap(imageFromClipboard);
            }

            return null;
        }

        //-------------------------------------------------------------------------------
        // UndoとRedoの履歴画像を破棄する処理
        //-------------------------------------------------------------------------------
        private void ClearHistory()
        {
            foreach (var bitmap in undoHistory)
            {
                bitmap.Dispose();
            }
            undoHistory.Clear();

            foreach (var bitmap in redoHistory)
            {
                bitmap.Dispose();
            }
            redoHistory.Clear();
        }

        private int SelectedAlpha => (int)alphaInput.Value;

        private int Tolerance => (int)toleranceInput.Value;

    }
}
