using System.Drawing.Imaging;

namespace Image_ToukaMan
{
    public partial class Form1
    {
        //-------------------------------------------------------------------------------
        // パン操作を除外してクリックによる編集を開始する処理
        //-------------------------------------------------------------------------------
        private void Canvas_MouseDown(object? sender, MouseEventArgs e)
        {
            if (currentBitmap is null || e.Button != MouseButtons.Left || currentMode == EditMode.Pan || canvas.IsPanning)
            {
                return;
            }

            var imagePoint = canvas.ClientToImage(e.Location);
            if (!IsInsideImage(imagePoint))
            {
                return;
            }

            if (currentMode == EditMode.Rectangle)
            {
                isRectangleDragging = true;
                dragStartPoint = imagePoint;
                dragCurrentPoint = imagePoint;
                canvas.SelectionRectangle = CreateRectangle(dragStartPoint, dragCurrentPoint);
                return;
            }

            if (currentMode == EditMode.Eraser)
            {
                BeginImageChange();
                isErasing = true;
                restoreOpaqueOnDrag = ModifierKeys.HasFlag(Keys.Shift);
                ApplyBrush(imagePoint, restoreOpaqueOnDrag ? 255 : SelectedAlpha);
                return;
            }

            ExecutePointAction(imagePoint, ModifierKeys.HasFlag(Keys.Shift));
        }

        //-------------------------------------------------------------------------------
        // 座標を表示し、パン以外のドラッグ編集を継続する処理
        //-------------------------------------------------------------------------------
        private void Canvas_MouseMove(object? sender, MouseEventArgs e)
        {
            var imagePoint = canvas.ClientToImage(e.Location);
            UpdateStatusText(imagePoint);

            if (currentBitmap is null || currentMode == EditMode.Pan || canvas.IsPanning)
            {
                return;
            }

            if (currentMode == EditMode.Rectangle && isRectangleDragging)
            {
                dragCurrentPoint = ClampToImage(imagePoint);
                canvas.SelectionRectangle = CreateRectangle(dragStartPoint, dragCurrentPoint);
                return;
            }

            if (currentMode == EditMode.Eraser && isErasing && e.Button == MouseButtons.Left && IsInsideImage(imagePoint))
            {
                ApplyBrush(imagePoint, restoreOpaqueOnDrag ? 255 : SelectedAlpha);
            }
        }

        //-------------------------------------------------------------------------------
        // パン操作を除外して範囲編集と消しゴム操作を終了する処理
        //-------------------------------------------------------------------------------
        private void Canvas_MouseUp(object? sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || currentBitmap is null || currentMode == EditMode.Pan || canvas.IsPanning)
            {
                return;
            }

            if (currentMode == EditMode.Rectangle && isRectangleDragging)
            {
                isRectangleDragging = false;
                dragCurrentPoint = ClampToImage(canvas.ClientToImage(e.Location));
                var rect = CreateRectangle(dragStartPoint, dragCurrentPoint);
                canvas.SelectionRectangle = Rectangle.Empty;
                if (rect.Width > 0 && rect.Height > 0)
                {
                    ApplyRectangle(rect, ModifierKeys.HasFlag(Keys.Shift) ? 255 : SelectedAlpha);
                }
            }

            if (currentMode == EditMode.Eraser)
            {
                isErasing = false;
            }
        }

        //-------------------------------------------------------------------------------
        // Ctrlとホイールでカーソル位置を基準に倍率を変更する処理
        //-------------------------------------------------------------------------------
        private void Canvas_MouseWheel(object? sender, MouseEventArgs e)
        {
            if (!ModifierKeys.HasFlag(Keys.Control))
            {
                return;
            }

            var nextZoom = e.Delta > 0 ? currentZoomPercent + 20 : currentZoomPercent - 20;
            SetZoomPercent(Math.Clamp(nextZoom, 20, 400), false, sender == canvas ? e.Location : null);
        }

        //-------------------------------------------------------------------------------
        // 現在のモードに対応する起点の透過処理を実行する処理
        //-------------------------------------------------------------------------------
        private void ExecutePointAction(Point imagePoint, bool restoreOpaque)
        {
            switch (currentMode)
            {
                case EditMode.Fill:
                    FloodFill(imagePoint, restoreOpaque ? 255 : SelectedAlpha);
                    break;
                case EditMode.ProtectedFill:
                    ProtectedFloodFill(imagePoint, restoreOpaque ? 255 : SelectedAlpha);
                    break;
                case EditMode.ColorSelect:
                    ApplyColorSelection(imagePoint, restoreOpaque ? 255 : SelectedAlpha);
                    break;
            }
        }

        //-------------------------------------------------------------------------------
        // ファイル選択ダイアログから画像を開く処理
        //-------------------------------------------------------------------------------
        private void OpenImage()
        {
            if (ConfirmDiscardChanges())
            {
                return;
            }

            using var dialog = new OpenFileDialog
            {
                Filter = "画像ファイル|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.tif;*.tiff;*.webp|すべてのファイル|*.*",
                Title = "画像を開く"
            };

            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                LoadImageFromFile(dialog.FileName);
            }
        }

        //-------------------------------------------------------------------------------
        // 共通処理で画像を読み込み編集画面へ渡す処理
        //-------------------------------------------------------------------------------
        private void LoadImageFromFile(string filePath)
        {
            try
            {
                using var bitmap = ImageProcessor.LoadBitmapFromFile(filePath);
                LoadBitmap(bitmap, filePath);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"画像を読み込めませんでした。\r\n{ex.Message}", "読み込みエラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        //-------------------------------------------------------------------------------
        // 履歴を初期化し新しい画像を編集対象へ設定する処理
        //-------------------------------------------------------------------------------
        private void LoadBitmap(Bitmap bitmap, string? filePath)
        {
            ClearHistory();
            currentBitmap?.Dispose();
            currentBitmap = ImageProcessor.CloneBitmap(bitmap);
            currentFilePath = filePath;
            isDirty = false;
            RefreshCanvas(false);
        }

        //-------------------------------------------------------------------------------
        // 現在の保存先へ画像を保存する処理
        //-------------------------------------------------------------------------------
        private void SaveImage()
        {
            if (currentBitmap is null)
            {
                return;
            }

            if (string.IsNullOrWhiteSpace(currentFilePath) || !string.Equals(Path.GetExtension(currentFilePath), ".png", StringComparison.OrdinalIgnoreCase))
            {
                SaveImageAs();
                return;
            }

            SaveToFile(currentFilePath);
        }

        //-------------------------------------------------------------------------------
        // 保存先を選択してPNGを保存する処理
        //-------------------------------------------------------------------------------
        private void SaveImageAs()
        {
            if (currentBitmap is null)
            {
                return;
            }

            using var dialog = new SaveFileDialog
            {
                Filter = "PNG ファイル|*.png",
                DefaultExt = "png",
                AddExtension = true,
                FileName = string.IsNullOrWhiteSpace(currentFilePath) ? "transparent.png" : $"{Path.GetFileNameWithoutExtension(currentFilePath)}.png"
            };

            if (dialog.ShowDialog(this) == DialogResult.OK)
            {
                SaveToFile(dialog.FileName);
            }
        }

        //-------------------------------------------------------------------------------
        // 現在の表示倍率でリサイズした画像をPNG保存する処理
        //-------------------------------------------------------------------------------
        private void SaveCurrentZoomImage()
        {
            if (currentBitmap is null)
            {
                return;
            }

            using var dialog = new SaveFileDialog
            {
                Filter = "PNG ファイル|*.png",
                DefaultExt = "png",
                AddExtension = true,
                FileName = CreateZoomSaveFileName()
            };

            if (dialog.ShowDialog(this) != DialogResult.OK)
            {
                return;
            }

            try
            {
                using var scaledBitmap = ImageProcessor.CreateScaledBitmap(currentBitmap, canvas.Zoom);
                scaledBitmap.Save(dialog.FileName, ImageFormat.Png);
                statusLabel.Text = $"現在の拡大率({currentZoomPercent}%)で保存しました: {Path.GetFileName(dialog.FileName)}";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"保存に失敗しました。\r\n{ex.Message}", "保存エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        //-------------------------------------------------------------------------------
        // 指定ファイルへPNGを保存して変更状態を解除する処理
        //-------------------------------------------------------------------------------
        private void SaveToFile(string filePath)
        {
            if (currentBitmap is null)
            {
                return;
            }

            try
            {
                currentBitmap.Save(filePath, ImageFormat.Png);
                currentFilePath = filePath;
                isDirty = false;
                UpdateWindowTitle();
                UpdateUiState();
                statusLabel.Text = $"保存しました: {Path.GetFileName(filePath)}";
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, $"保存に失敗しました。\r\n{ex.Message}", "保存エラー", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        //-------------------------------------------------------------------------------
        // ドロップされたファイル・フォルダ内の対応画像を選択した形式へ一括変換する処理
        //-------------------------------------------------------------------------------
        private void ConvertDroppedPaths(string[] droppedPaths)
        {
            var imageFiles = ImageProcessor.CollectConversionTargets(droppedPaths);

            if (imageFiles.Length == 0)
            {
                MessageBox.Show(this, "変換対象の画像が見つかりませんでした。", "画像変換", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            ImageConvertFormat format;
            using (var dialog = new ConvertFormatDialog(imageFiles.Length))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK)
                {
                    return;
                }

                format = dialog.SelectedFormat;
            }

            var formatLabel = ImageProcessor.GetFormatLabel(format);
            var result = ImageProcessor.ConvertFiles(imageFiles, format, null, false);
            if (result.SkippedCount == imageFiles.Length)
            {
                MessageBox.Show(this, $"すべての画像が既に {formatLabel} 形式のため、変換対象はありませんでした。", "画像変換", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            var outputFolderName = $"変換後_{formatLabel}";
            var convertedCount = result.ConvertedCount;
            var failedFiles = result.FailedFiles.Select(Path.GetFileName).ToList();

            statusLabel.Text = $"画像変換が完了しました: {convertedCount} 件";
            CloseConversionOverlay();

            if (failedFiles.Count == 0)
            {
                MessageBox.Show(this, $"{convertedCount} 件の画像を {formatLabel} に変換しました。\r\n保存先: {outputFolderName} フォルダ", "画像変換", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            MessageBox.Show(
                this,
                $"{convertedCount} 件の画像を {formatLabel} に変換しました。\r\n保存先: {outputFolderName} フォルダ\r\n失敗: {failedFiles.Count} 件\r\n\r\n{string.Join("\r\n", failedFiles.Take(10))}",
                "画像変換",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        //-------------------------------------------------------------------------------
        // 現在の表示倍率保存に使うファイル名を作成する処理
        //-------------------------------------------------------------------------------
        private string CreateZoomSaveFileName()
        {
            var baseName = string.IsNullOrWhiteSpace(currentFilePath) ? "transparent" : Path.GetFileNameWithoutExtension(currentFilePath);
            return $"{baseName}_{currentZoomPercent}percent.png";
        }

        //-------------------------------------------------------------------------------
        // 編集中の画像をコピーしてUIを更新する処理
        //-------------------------------------------------------------------------------
        private void CopyImageToClipboard()
        {
            if (currentBitmap is null)
            {
                return;
            }

            CopyBitmapWithTransparencyToClipboard(currentBitmap);
            statusLabel.Text = "現在の画像をクリップボードにコピーしました。";
            UpdateUiState();
        }

        //-------------------------------------------------------------------------------
        // 未保存の変更を確認してクリップボードの画像を開く処理
        //-------------------------------------------------------------------------------
        private void PasteImageFromClipboard()
        {
            if (!Clipboard.ContainsImage() && Clipboard.GetDataObject()?.GetDataPresent("PNG") != true)
            {
                MessageBox.Show(this, "クリップボードに画像がありません。", "貼り付け", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            if (ConfirmDiscardChanges())
            {
                return;
            }

            using var bitmap = GetBitmapFromClipboardPreservingTransparency();
            if (bitmap is null)
            {
                return;
            }

            LoadBitmap(bitmap, null);
        }

        //-------------------------------------------------------------------------------
        // 現在の画像をRedo履歴へ保存し直前の画像へ戻す処理
        //-------------------------------------------------------------------------------
        private void Undo()
        {
            if (currentBitmap is null || undoHistory.Count == 0)
            {
                return;
            }

            redoHistory.Add(ImageProcessor.CloneBitmap(currentBitmap));
            if (redoHistory.Count > HistoryLimit)
            {
                redoHistory[0].Dispose();
                redoHistory.RemoveAt(0);
            }

            currentBitmap.Dispose();
            currentBitmap = undoHistory[^1];
            undoHistory.RemoveAt(undoHistory.Count - 1);
            isDirty = true;
            RefreshCanvas();
        }

        //-------------------------------------------------------------------------------
        // 現在の画像をUndo履歴へ保存し取り消した編集を再適用する処理
        //-------------------------------------------------------------------------------
        private void Redo()
        {
            if (currentBitmap is null || redoHistory.Count == 0)
            {
                return;
            }

            undoHistory.Add(ImageProcessor.CloneBitmap(currentBitmap));
            if (undoHistory.Count > HistoryLimit)
            {
                undoHistory[0].Dispose();
                undoHistory.RemoveAt(0);
            }

            currentBitmap.Dispose();
            currentBitmap = redoHistory[^1];
            redoHistory.RemoveAt(redoHistory.Count - 1);
            isDirty = true;
            RefreshCanvas();
        }

        //-------------------------------------------------------------------------------
        // 編集前の画像を履歴へ保存し変更済み状態にする処理
        //-------------------------------------------------------------------------------
        private void BeginImageChange()
        {
            if (currentBitmap is null)
            {
                return;
            }

            undoHistory.Add(ImageProcessor.CloneBitmap(currentBitmap));
            if (undoHistory.Count > HistoryLimit)
            {
                undoHistory[0].Dispose();
                undoHistory.RemoveAt(0);
            }

            foreach (var redo in redoHistory)
            {
                redo.Dispose();
            }

            redoHistory.Clear();
            isDirty = true;
            UpdateWindowTitle();
            UpdateUiState();
        }
    }
}
