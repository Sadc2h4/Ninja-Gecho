using System.Resources;

namespace Image_ToukaMan
{
    public partial class Form1 : Form
    {
        private const int HistoryLimit = 20;

        private readonly List<Bitmap> undoHistory = [];
        private readonly List<Bitmap> redoHistory = [];
        private readonly Dictionary<int, float> zoomTable = new()
        {
            [25] = 0.25f,
            [50] = 0.5f,
            [100] = 1.0f,
            [200] = 2.0f,
            [300] = 3.0f,
            [400] = 4.0f
        };
        private readonly int[] zoomPresetPercents = [25, 50, 100, 200, 300, 400];
        private static readonly ResourceManager AppResourceManager = new("Image_ToukaMan.AppResources", typeof(Form1).Assembly);

        private NumericUpDown alphaInput = null!;
        private NumericUpDown toleranceInput = null!;
        private TrackBar alphaTrackBar = null!;
        private TrackBar toleranceTrackBar = null!;
        private ComboBox zoomComboBox = null!;
        private ComboBox backgroundComboBox = null!;
        private ComboBox eraserShapeComboBox = null!;
        private NumericUpDown eraserSizeInput = null!;
        private TrackBar eraserSizeTrackBar = null!;

        private Bitmap? currentBitmap;
        private string? currentFilePath;
        private ConversionOverlayForm? conversionOverlay;
        private bool isDirty;
        private EditMode currentMode = EditMode.Fill;
        private bool isRectangleDragging;
        private bool isErasing;
        private bool restoreOpaqueOnDrag;
        private Point dragStartPoint;
        private Point dragCurrentPoint;
        private Point dragStartClientPoint;
        private bool rectangleDragThresholdReached;
        private Rectangle selectedRegion;
        private Point previousEraserPoint;
        private int currentZoomPercent = 100;

        private readonly string? initialFilePath;
        private EditMode previousEditMode = EditMode.Fill;

        //-------------------------------------------------------------------------------
        // デザイナー用に引数なしでフォームを初期化する処理
        //-------------------------------------------------------------------------------
        public Form1() : this(null)
        {
        }

        //-------------------------------------------------------------------------------
        // 起動時に開く画像を保持してフォームを初期化する処理
        //-------------------------------------------------------------------------------
        public Form1(string? initialFilePath)
        {
            this.initialFilePath = initialFilePath;
            InitializeComponent();
        }

        //-------------------------------------------------------------------------------
        // 画面の初期設定を行い、指定があれば起動時の画像を開く処理
        //-------------------------------------------------------------------------------
        private void Form1_Load(object sender, EventArgs e)
        {
            InitializeHostedControls();
            InitializeCanvas();
            WireCommands();
            ApplyAppIcon();
            LoadToolbarIcons();
            SetEditMode(EditMode.Fill);
            ApplyBackgroundSelection();
            ApplyZoomSelection();
            UpdateWindowTitle();
            UpdateUiState();
            statusLabel.Text = "画像を開くか貼り付けてください。";
            if (initialFilePath is not null) LoadImageFromFile(initialFilePath);
        }

        //-------------------------------------------------------------------------------
        // ツールバー内の数値入力と選択欄を初期化する処理
        //-------------------------------------------------------------------------------
        private void InitializeHostedControls()
        {
            alphaInput = (NumericUpDown)alphaInputHost.Control;
            toleranceInput = (NumericUpDown)toleranceInputHost.Control;
            alphaTrackBar = (TrackBar)alphaTrackHost.Control;
            toleranceTrackBar = (TrackBar)toleranceTrackHost.Control;
            zoomComboBox = (ComboBox)zoomComboHost.Control;
            backgroundComboBox = (ComboBox)backgroundComboHost.Control;
            eraserShapeComboBox = (ComboBox)eraserShapeComboHost.Control;
            eraserSizeInput = (NumericUpDown)eraserSizeInputHost.Control;
            eraserSizeTrackBar = (TrackBar)eraserSizeTrackHost.Control;

            ConfigureNumberInput(alphaInput, 0);
            ConfigureNumberInput(toleranceInput, 0);
            ConfigureTrackBar(alphaTrackBar, 0);
            ConfigureTrackBar(toleranceTrackBar, 0);
            ConfigureHost(alphaInputHost, 56);
            ConfigureHost(toleranceInputHost, 56);
            ConfigureHost(alphaTrackHost, 130);
            ConfigureHost(toleranceTrackHost, 130);

            zoomComboBox.DropDownStyle = ComboBoxStyle.DropDown;
            zoomComboBox.Width = 88;
            zoomComboBox.Items.AddRange(["25%", "50%", "100%", "200%", "300%", "400%"]);
            zoomComboBox.Text = "100%";
            ConfigureHost(zoomComboHost, 88);

            backgroundComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            backgroundComboBox.Width = 72;
            backgroundComboBox.Items.AddRange(["灰", "緑", "黒", "白"]);
            backgroundComboBox.SelectedItem = "灰";
            ConfigureHost(backgroundComboHost, 72);

            eraserShapeComboBox.DropDownStyle = ComboBoxStyle.DropDownList;
            eraserShapeComboBox.Width = 72;
            eraserShapeComboBox.Items.AddRange(["四角", "丸"]);
            eraserShapeComboBox.SelectedIndex = 0;
            ConfigureHost(eraserShapeComboHost, 72);
            ConfigureNumberInput(eraserSizeInput, 16);
            eraserSizeInput.Minimum = 1;
            eraserSizeInput.Maximum = 200;
            ConfigureHost(eraserSizeInputHost, 56);
            ConfigureTrackBar(eraserSizeTrackBar, 16);
            eraserSizeTrackBar.Minimum = 1;
            eraserSizeTrackBar.Maximum = 200;
            eraserSizeTrackBar.Width = 160;
            ConfigureHost(eraserSizeTrackHost, 160);
        }

        //-------------------------------------------------------------------------------
        // 不透明度と許容度の数値入力を設定する処理
        //-------------------------------------------------------------------------------
        private static void ConfigureNumberInput(NumericUpDown input, int value)
        {
            input.Minimum = 0;
            input.Maximum = 255;
            input.Value = value;
            input.Width = 56;
            input.BorderStyle = BorderStyle.FixedSingle;
        }

        //-------------------------------------------------------------------------------
        // 不透明度と許容度のスライダーを設定する処理
        //-------------------------------------------------------------------------------
        private static void ConfigureTrackBar(TrackBar trackBar, int value)
        {
            trackBar.Minimum = 0;
            trackBar.Maximum = 255;
            trackBar.Value = value;
            trackBar.Width = 120;
            trackBar.TickStyle = TickStyle.None;
            trackBar.AutoSize = false;
            trackBar.Height = 24;
        }

        //-------------------------------------------------------------------------------
        // ツールバー内のコントロール幅を設定する処理
        //-------------------------------------------------------------------------------
        private static void ConfigureHost(ToolStripControlHost host, int width)
        {
            host.AutoSize = false;
            host.Width = width;
        }

        //-------------------------------------------------------------------------------
        // キャンバスをパネル全面に配置してドロップを有効にする処理
        //-------------------------------------------------------------------------------
        private void InitializeCanvas()
        {
            canvas.Dock = DockStyle.Fill;
            AllowDrop = true;
            canvasPanel.AllowDrop = true;
        }

        //-------------------------------------------------------------------------------
        // メニューとツールバーおよびキャンバスのイベントを接続する処理
        //-------------------------------------------------------------------------------
        private void WireCommands()
        {
            openMenuItem.Click += (_, _) => OpenImage();
            saveMenuItem.Click += (_, _) => SaveImage();
            saveAsMenuItem.Click += (_, _) => SaveImageAs();
            saveCurrentZoomMenuItem.Click += (_, _) => SaveCurrentZoomImage();
            exitMenuItem.Click += (_, _) => Close();
            undoMenuItem.Click += (_, _) => Undo();
            redoMenuItem.Click += (_, _) => Redo();
            copyMenuItem.Click += (_, _) => CopyImageToClipboard();
            pasteMenuItem.Click += (_, _) => PasteImageFromClipboard();
            fillModeMenuItem.Click += (_, _) => SetEditMode(EditMode.Fill);
            protectedFillModeMenuItem.Click += (_, _) => SetEditMode(EditMode.ProtectedFill);
            rectangleModeMenuItem.Click += (_, _) => SetEditMode(EditMode.Rectangle);
            colorModeMenuItem.Click += (_, _) => SetEditMode(EditMode.ColorSelect);
            eraserModeMenuItem.Click += (_, _) => SetEditMode(EditMode.Eraser);
            panModeMenuItem.Click += (_, _) => TogglePanMode();
            finishMenuItem.Click += (_, _) => FinishEdges();
            convertMenuItem.Click += (_, _) => ShowConversionOverlay();
            usageMenuItem.Click += (_, _) => ShowHelpMessage();

            toolbarVisibleMenuItem.CheckedChanged += (_, _) => toolStrip1.Visible = toolbarVisibleMenuItem.Checked;
            eraserSettingsVisibleMenuItem.CheckedChanged += (_, _) => eraserToolStrip.Visible = eraserSettingsVisibleMenuItem.Checked;
            statusbarVisibleMenuItem.CheckedChanged += (_, _) => statusStrip1.Visible = statusbarVisibleMenuItem.Checked;

            openButton.Click += (_, _) => OpenImage();
            saveButton.Click += (_, _) => SaveImage();
            pasteButton.Click += (_, _) => PasteImageFromClipboard();
            undoButton.Click += (_, _) => Undo();
            redoButton.Click += (_, _) => Redo();
            fillModeButton.Click += (_, _) => SetEditMode(EditMode.Fill);
            protectedFillModeButton.Click += (_, _) => SetEditMode(EditMode.ProtectedFill);
            rectangleModeButton.Click += (_, _) => SetEditMode(EditMode.Rectangle);
            colorModeButton.Click += (_, _) => SetEditMode(EditMode.ColorSelect);
            eraserModeButton.Click += (_, _) => SetEditMode(EditMode.Eraser);
            panModeButton.Click += (_, _) => TogglePanMode();
            finishButton.Click += (_, _) => FinishEdges();

            contextCopyMenuItem.Click += (_, _) => CopyImageToClipboard();
            selectionEraseMenuItem.Click += (_, _) => ApplySelectionAlpha(SelectedAlpha);
            selectionRestoreMenuItem.Click += (_, _) => ApplySelectionAlpha(255);
            selectionCropMenuItem.Click += (_, _) => CropSelection();
            selectionSaveMenuItem.Click += (_, _) => SaveSelection();
            selectionCopyMenuItem.Click += (_, _) => CopySelection();
            selectionClearMenuItem.Click += (_, _) => ClearSelection();
            contextFinishMenuItem.Click += (_, _) => FinishEdges();
            contextFlipHorizontalMenuItem.Click += (_, _) => ApplyTransform(RotateFlipType.RotateNoneFlipX);
            contextFlipVerticalMenuItem.Click += (_, _) => ApplyTransform(RotateFlipType.RotateNoneFlipY);
            contextRotateRightMenuItem.Click += (_, _) => ApplyTransform(RotateFlipType.Rotate90FlipNone);
            contextRotateLeftMenuItem.Click += (_, _) => ApplyTransform(RotateFlipType.Rotate270FlipNone);

            alphaInput.ValueChanged += (_, _) => SyncAlphaFromInput();
            alphaTrackBar.ValueChanged += (_, _) => SyncAlphaFromTrack();
            toleranceInput.ValueChanged += (_, _) => SyncToleranceFromInput();
            toleranceTrackBar.ValueChanged += (_, _) => SyncToleranceFromTrack();
            eraserSizeInput.ValueChanged += (_, _) => SyncEraserSizeFromInput();
            eraserSizeTrackBar.ValueChanged += (_, _) => SyncEraserSizeFromTrack();
            zoomComboBox.SelectedIndexChanged += (_, _) => ApplyZoomSelection();
            zoomComboBox.Leave += (_, _) => ApplyZoomSelection();
            zoomComboBox.KeyDown += ZoomComboBox_KeyDown;
            backgroundComboBox.SelectedIndexChanged += (_, _) => ApplyBackgroundSelection();

            canvas.MouseDown += Canvas_MouseDown;
            canvas.MouseMove += Canvas_MouseMove;
            canvas.MouseUp += Canvas_MouseUp;
            canvas.MouseLeave += Canvas_MouseLeave;
            canvas.MouseWheel += Canvas_MouseWheel;
            canvasPanel.MouseWheel += Canvas_MouseWheel;
            toolStrip1.MouseWheel += Canvas_MouseWheel;
            menuStrip1.MouseWheel += Canvas_MouseWheel;
            statusStrip1.MouseWheel += Canvas_MouseWheel;

            canvasMenuStrip.Opening += CanvasMenuStrip_Opening;
            DragEnter += Form1_DragEnter;
            DragDrop += Form1_DragDrop;
            canvasPanel.DragEnter += Form1_DragEnter;
            canvasPanel.DragDrop += Form1_DragDrop;
            canvas.DragEnter += Form1_DragEnter;
            canvas.DragDrop += Form1_DragDrop;
            FormClosing += Form1_FormClosing;
            editMenuItem.DropDownOpening += (_, _) => UpdateModeChecks();
        }

        //-------------------------------------------------------------------------------
        // ツールバーに各モードのアイコンを読み込む処理
        //-------------------------------------------------------------------------------
        private void LoadToolbarIcons()
        {
            LoadToolbarButtonIcon(openButton, "OpenButtonIcon", "画像を開く");
            LoadToolbarButtonIcon(saveButton, "SaveButtonIcon", "画像を保存");
            LoadToolbarButtonIcon(pasteButton, "PasteButtonIcon", "クリップボードから貼り付け");
            LoadToolbarButtonIcon(undoButton, "UndoButtonIcon", "元に戻す");
            LoadToolbarButtonIcon(redoButton, "RedoButtonIcon", "やり直す");
            LoadToolbarButtonIcon(fillModeButton, "FillButtonIcon", "塗りつぶしモード");
            LoadToolbarButtonIcon(protectedFillModeButton, "ProtectedFillButtonIcon", "主線保護塗りつぶしモード");
            LoadToolbarButtonIcon(rectangleModeButton, "RectangleButtonIcon", "四角形モード");
            LoadToolbarButtonIcon(colorModeButton, "ColorButtonIcon", "色選択モード");
            LoadToolbarButtonIcon(eraserModeButton, "EraserButtonIcon", "消しゴムモード");
            LoadToolbarButtonIcon(panModeButton, "MoveButtonIcon", "移動モード（もう一度押すと解除）");
            LoadToolbarButtonIcon(finishButton, "FinishButtonIcon", "フィニッシュ");
        }

        //-------------------------------------------------------------------------------
        // Enterキーで入力した表示倍率を適用する処理
        //-------------------------------------------------------------------------------
        private void ZoomComboBox_KeyDown(object? sender, KeyEventArgs e)
        {
            if (e.KeyCode != Keys.Enter)
            {
                return;
            }

            ApplyZoomSelection();
            e.Handled = true;
            e.SuppressKeyPress = true;
        }

        //-------------------------------------------------------------------------------
        // リソースからボタンのアイコンと説明を設定する処理
        //-------------------------------------------------------------------------------
        private static void LoadToolbarButtonIcon(ToolStripButton button, string resourceKey, string toolTip)
        {
            button.AutoSize = false;
            button.Size = new Size(28, 28);
            button.DisplayStyle = ToolStripItemDisplayStyle.None;
            button.Text = string.Empty;
            button.ToolTipText = toolTip;
            button.BackgroundImageLayout = ImageLayout.Zoom;

            if (AppResourceManager.GetObject(resourceKey) is not Bitmap resourceBitmap)
            {
                return;
            }

            button.BackgroundImage = new Bitmap(resourceBitmap);
        }

        //-------------------------------------------------------------------------------
        // アプリケーションのアイコンをフォームへ設定する処理
        //-------------------------------------------------------------------------------
        private void ApplyAppIcon()
        {
            if (AppResourceManager.GetObject("AppIcon") is not Icon resourceIcon)
            {
                return;
            }

            Icon = (Icon)resourceIcon.Clone();
        }

        //-------------------------------------------------------------------------------
        // 数値入力の不透明度をスライダーへ反映する処理
        //-------------------------------------------------------------------------------
        private void SyncAlphaFromInput()
        {
            if (alphaTrackBar.Value != (int)alphaInput.Value)
            {
                alphaTrackBar.Value = (int)alphaInput.Value;
            }
        }

        //-------------------------------------------------------------------------------
        // スライダーの不透明度を数値入力へ反映する処理
        //-------------------------------------------------------------------------------
        private void SyncAlphaFromTrack()
        {
            if (alphaInput.Value != alphaTrackBar.Value)
            {
                alphaInput.Value = alphaTrackBar.Value;
            }
        }

        //-------------------------------------------------------------------------------
        // 数値入力の誤差許容度をスライダーへ反映する処理
        //-------------------------------------------------------------------------------
        private void SyncToleranceFromInput()
        {
            if (toleranceTrackBar.Value != (int)toleranceInput.Value)
            {
                toleranceTrackBar.Value = (int)toleranceInput.Value;
            }
        }

        //-------------------------------------------------------------------------------
        // スライダーの誤差許容度を数値入力へ反映する処理
        //-------------------------------------------------------------------------------
        private void SyncToleranceFromTrack()
        {
            if (toleranceInput.Value != toleranceTrackBar.Value)
            {
                toleranceInput.Value = toleranceTrackBar.Value;
            }
        }

        //-------------------------------------------------------------------------------
        // 消しゴムの数値入力をスライダーへ反映する処理
        //-------------------------------------------------------------------------------
        private void SyncEraserSizeFromInput()
        {
            if (eraserSizeTrackBar.Value != (int)eraserSizeInput.Value)
                eraserSizeTrackBar.Value = (int)eraserSizeInput.Value;
        }

        //-------------------------------------------------------------------------------
        // 消しゴムのスライダーを数値入力へ反映する処理
        //-------------------------------------------------------------------------------
        private void SyncEraserSizeFromTrack()
        {
            if (eraserSizeInput.Value != eraserSizeTrackBar.Value)
                eraserSizeInput.Value = eraserSizeTrackBar.Value;
        }

        //-------------------------------------------------------------------------------
        // 選択範囲メニューの表示と画像操作の有効状態を切り替える処理
        //-------------------------------------------------------------------------------
        private void CanvasMenuStrip_Opening(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            var hasImage = currentBitmap is not null;
            var hasSelection = hasImage && !selectedRegion.IsEmpty && !isRectangleDragging;
            selectionEraseMenuItem.Visible = hasSelection;
            selectionRestoreMenuItem.Visible = hasSelection;
            selectionCropMenuItem.Visible = hasSelection;
            selectionSaveMenuItem.Visible = hasSelection;
            selectionCopyMenuItem.Visible = hasSelection;
            selectionClearMenuItem.Visible = hasSelection;
            selectionSeparator.Visible = hasSelection;
            foreach (ToolStripItem item in canvasMenuStrip.Items)
            {
                if (item is ToolStripSeparator)
                {
                    continue;
                }

                item.Enabled = hasImage;
            }
        }

        //-------------------------------------------------------------------------------
        // 未保存の変更を確認して終了を制御する処理
        //-------------------------------------------------------------------------------
        private void Form1_FormClosing(object? sender, FormClosingEventArgs e)
        {
            if (ConfirmDiscardChanges(closing: true))
            {
                e.Cancel = true;
            }
        }

        //-------------------------------------------------------------------------------
        // 対応画像とフォルダおよび画像データのドロップを受け付ける処理
        //-------------------------------------------------------------------------------
        private void Form1_DragEnter(object? sender, DragEventArgs e)
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] files &&
                files.Any(path => Directory.Exists(path) || ImageProcessor.IsSupportedImageFile(path)))
            {
                e.Effect = DragDropEffects.Copy;
                return;
            }

            if (e.Data?.GetDataPresent(DataFormats.Bitmap) == true)
            {
                e.Effect = DragDropEffects.Copy;
            }
        }

        //-------------------------------------------------------------------------------
        // 通常のドロップでは最初の対応画像を編集用に開く処理
        //-------------------------------------------------------------------------------
        private void Form1_DragDrop(object? sender, DragEventArgs e)
        {
            if (e.Data?.GetData(DataFormats.FileDrop) is string[] files && files.Length > 0)
            {
                var imageFile = files.FirstOrDefault(path => File.Exists(path) && ImageProcessor.IsSupportedImageFile(path));
                if (imageFile is null)
                {
                    statusLabel.Text = "フォルダや複数画像の拡張子変換は、メニューの「画像変換」を押してからドロップしてください。";
                    return;
                }
                if (ConfirmDiscardChanges()) return;
                LoadImageFromFile(imageFile);
                if (files.Length > 1)
                    statusLabel.Text = "複数ドロップされたため最初の画像を開きました。一括変換はメニューの「画像変換」から行えます。";
                return;
            }
            if (e.Data?.GetData(DataFormats.Bitmap) is Image image)
            {
                if (ConfirmDiscardChanges()) return;
                using var bitmap = new Bitmap(image);
                LoadBitmap(bitmap, null);
            }
        }

        //-------------------------------------------------------------------------------
        // 画像変換の導線となる半透明スクリーンを表示する処理
        //-------------------------------------------------------------------------------
        private void ShowConversionOverlay()
        {
            if (conversionOverlay is { IsDisposed: false })
            {
                conversionOverlay.Activate();
                return;
            }

            conversionOverlay = new ConversionOverlayForm(this, ConvertDroppedPaths);
            conversionOverlay.FormClosed += (_, _) => conversionOverlay = null;
            conversionOverlay.Show(this);
        }

        //-------------------------------------------------------------------------------
        // 表示中の半透明スクリーンを閉じる処理
        //-------------------------------------------------------------------------------
        private void CloseConversionOverlay()
        {
            if (conversionOverlay is { IsDisposed: false } overlay)
            {
                // ドロップイベント処理中でも安全に閉じられるよう遅延実行する
                overlay.BeginInvoke(overlay.Close);
            }
        }

        //-------------------------------------------------------------------------------
        // 編集モードと移動操作を切り替えて選択状態を更新する処理
        //-------------------------------------------------------------------------------
        private void SetEditMode(EditMode mode)
        {
            if (mode == EditMode.Pan && currentMode != EditMode.Pan) previousEditMode = currentMode;
            // 選択範囲は四角形モードと移動モードの間だけ保持し、他のモードへ切り替えたら解除する
            if (mode is EditMode.Rectangle or EditMode.Pan)
            {
                isRectangleDragging = false;
            }
            else
            {
                ClearSelection();
            }
            isErasing = false;
            canvas.BrushPreviewBounds = Rectangle.Empty;
            currentMode = mode;
            canvas.PanWithLeftButton = mode == EditMode.Pan;
            UpdateModeChecks();
            modeStatusLabel.Text = $"モード: {GetModeLabel(mode)}";
            canvas.Cursor = mode == EditMode.Pan ? Cursors.Hand : Cursors.Cross;
        }

        //-------------------------------------------------------------------------------
        // 移動モードを切り替え、解除時には直前の編集モードへ戻す処理
        //-------------------------------------------------------------------------------
        private void TogglePanMode()
        {
            SetEditMode(currentMode == EditMode.Pan ? previousEditMode : EditMode.Pan);
        }

        //-------------------------------------------------------------------------------
        // 現在のモードに合わせてボタンとメニューを選択表示する処理
        //-------------------------------------------------------------------------------
        private void UpdateModeChecks()
        {
            panModeButton.Checked = currentMode == EditMode.Pan;
            panModeMenuItem.Checked = currentMode == EditMode.Pan;
            fillModeButton.Checked = currentMode == EditMode.Fill;
            protectedFillModeButton.Checked = currentMode == EditMode.ProtectedFill;
            rectangleModeButton.Checked = currentMode == EditMode.Rectangle;
            colorModeButton.Checked = currentMode == EditMode.ColorSelect;
            eraserModeButton.Checked = currentMode == EditMode.Eraser;
            fillModeMenuItem.Checked = currentMode == EditMode.Fill;
            protectedFillModeMenuItem.Checked = currentMode == EditMode.ProtectedFill;
            rectangleModeMenuItem.Checked = currentMode == EditMode.Rectangle;
            colorModeMenuItem.Checked = currentMode == EditMode.ColorSelect;
            eraserModeMenuItem.Checked = currentMode == EditMode.Eraser;
        }

        //-------------------------------------------------------------------------------
        // 編集モードの日本語表示名を取得する処理
        //-------------------------------------------------------------------------------
        private static string GetModeLabel(EditMode mode)
        {
            return mode switch
            {
                EditMode.Fill => "塗りつぶし",
                EditMode.ProtectedFill => "主線保護塗りつぶし",
                EditMode.Rectangle => "四角形",
                EditMode.ColorSelect => "色選択",
                EditMode.Eraser => "消しゴム",
                EditMode.Pan => "移動",
                _ => mode.ToString()
            };
        }

        //-------------------------------------------------------------------------------
        // キャンバス上の選択操作と保存・貼り付けのショートカットを処理する処理
        //-------------------------------------------------------------------------------
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (canvas.Focused)
            {
                if (keyData == Keys.Escape)
                {
                    ClearSelection();
                    return true;
                }
                if (keyData == Keys.Delete && !selectedRegion.IsEmpty && !isRectangleDragging && !canvas.IsPanning)
                {
                    ApplySelectionAlpha(SelectedAlpha);
                    return true;
                }
            }

            if (keyData == (Keys.Control | Keys.V))
            {
                PasteImageFromClipboard();
                return true;
            }

            if (keyData == (Keys.Control | Keys.S))
            {
                SaveImage();
                return true;
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        //-------------------------------------------------------------------------------
        // 履歴と編集中の画像を破棄する処理
        //-------------------------------------------------------------------------------
        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            ClearHistory();
            currentBitmap?.Dispose();
            base.OnFormClosed(e);
        }

        private enum EditMode
        {
            Fill,
            ProtectedFill,
            Rectangle,
            ColorSelect,
            Eraser,
            Pan
        }
    }
}
