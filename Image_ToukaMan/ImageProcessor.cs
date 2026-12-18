using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace Image_ToukaMan
{
    internal enum BrushShape { Square, Circle }

    internal static class ImageProcessor
    {
        //-------------------------------------------------------------------------------
        // 上書き可否に応じて出力ファイルを開きPNGで保存する処理
        //-------------------------------------------------------------------------------
        internal static void SavePng(Bitmap bitmap, string filePath, bool overwrite)
        {
            using var stream = new FileStream(filePath, overwrite ? FileMode.Create : FileMode.CreateNew, FileAccess.Write);
            bitmap.Save(stream, ImageFormat.Png);
        }

        //-------------------------------------------------------------------------------
        // 同形式をスキップし、指定した出力先へ画像を変換して結果を集める処理
        //-------------------------------------------------------------------------------
        internal static ConversionResult ConvertFiles(
            (string FilePath, string BaseDirectory)[] targets,
            ImageConvertFormat format, string? outputDirectory, bool overwrite)
        {
            var result = new ConversionResult();
            var extensions = GetFormatExtensions(format);
            foreach (var (filePath, baseDirectory) in targets)
            {
                if (extensions.Contains(Path.GetExtension(filePath), StringComparer.OrdinalIgnoreCase))
                {
                    result.SkippedCount++;
                    continue;
                }
                try
                {
                    var directory = Path.GetFullPath(outputDirectory ?? Path.Combine(baseDirectory, $"変換後_{GetFormatLabel(format)}"));
                    Directory.CreateDirectory(directory);
                    var extension = GetFormatSaveExtension(format);
                    var output = overwrite
                        ? Path.Combine(directory, Path.GetFileNameWithoutExtension(filePath) + extension)
                        : CreateAvailableSavePath(filePath, directory, extension);
                    using var bitmap = LoadBitmapFromFile(filePath);
                    SaveBitmapAsFormat(bitmap, output, format);
                    result.ConvertedCount++;
                    result.OutputFiles.Add(output);
                }
                catch (Exception ex)
                {
                    result.FailedFiles.Add(Path.GetFullPath(filePath));
                    result.Errors.Add($"{filePath}: {ex.Message}");
                }
            }
            return result;
        }

        private const int LineProtectionRadius = 3;
        internal static readonly string[] SupportedImageExtensions =
        [
            ".png",
            ".jpg",
            ".jpeg",
            ".jfif",
            ".bmp",
            ".gif",
            ".tif",
            ".tiff",
            ".webp"
        ];

        //-------------------------------------------------------------------------------
        // クリックした点と同じ色がつながっている範囲を透過する処理
        //-------------------------------------------------------------------------------
        internal static void FloodFill(Bitmap bitmap, Point startPoint, int targetAlpha, int tolerance)
        {
            EditBitmapPixels(bitmap, pixels =>
            {
                var sourceColor = pixels.GetColor(startPoint.X, startPoint.Y);
                var visited = new bool[pixels.Width * pixels.Height];
                var queue = new Queue<Point>();
                queue.Enqueue(startPoint);

                while (queue.Count > 0)
                {
                    var point = queue.Dequeue();
                    if (point.X < 0 || point.Y < 0 || point.X >= pixels.Width || point.Y >= pixels.Height)
                    {
                        continue;
                    }

                    var index = (point.Y * pixels.Width) + point.X;
                    if (visited[index])
                    {
                        continue;
                    }

                    visited[index] = true;
                    if (!pixels.IsColorMatch(point.X, point.Y, sourceColor, tolerance))
                    {
                        continue;
                    }

                    pixels.SetAlpha(point.X, point.Y, targetAlpha);
                    queue.Enqueue(new Point(point.X - 1, point.Y));
                    queue.Enqueue(new Point(point.X + 1, point.Y));
                    queue.Enqueue(new Point(point.X, point.Y - 1));
                    queue.Enqueue(new Point(point.X, point.Y + 1));
                }
            });
        }

        //-------------------------------------------------------------------------------
        // 主線の線抜けを保護しながらクリック範囲を透過する処理
        //-------------------------------------------------------------------------------
        internal static void ProtectedFloodFill(Bitmap bitmap, Point startPoint, int targetAlpha, int tolerance)
        {
            EditBitmapPixels(bitmap, pixels =>
            {
                var sourceColor = pixels.GetColor(startPoint.X, startPoint.Y);
                var protectedLineMask = CreateProtectedLineMask(pixels, sourceColor, tolerance);
                var visited = new bool[pixels.Width * pixels.Height];
                var queue = new Queue<Point>();
                queue.Enqueue(startPoint);

                while (queue.Count > 0)
                {
                    var point = queue.Dequeue();
                    if (point.X < 0 || point.Y < 0 || point.X >= pixels.Width || point.Y >= pixels.Height)
                    {
                        continue;
                    }

                    var index = (point.Y * pixels.Width) + point.X;
                    if (visited[index] || protectedLineMask[index])
                    {
                        continue;
                    }

                    visited[index] = true;
                    if (!pixels.IsColorMatch(point.X, point.Y, sourceColor, tolerance))
                    {
                        continue;
                    }

                    pixels.SetAlpha(point.X, point.Y, targetAlpha);
                    queue.Enqueue(new Point(point.X - 1, point.Y));
                    queue.Enqueue(new Point(point.X + 1, point.Y));
                    queue.Enqueue(new Point(point.X, point.Y - 1));
                    queue.Enqueue(new Point(point.X, point.Y + 1));
                }
            });
        }

        //-------------------------------------------------------------------------------
        // クリックした点と同じ色の全ピクセルを透過する処理
        //-------------------------------------------------------------------------------
        internal static void ApplyColorSelection(Bitmap bitmap, Color sourceColor, int targetAlpha, int tolerance)
        {
            EditBitmapPixels(bitmap, pixels =>
            {
                for (var y = 0; y < pixels.Height; y++)
                {
                    for (var x = 0; x < pixels.Width; x++)
                    {
                        if (pixels.IsColorMatch(x, y, sourceColor, tolerance))
                        {
                            pixels.SetAlpha(x, y, targetAlpha);
                        }
                    }
                }
            });
        }

        //-------------------------------------------------------------------------------
        // 指定した四角形の範囲を透過する処理
        //-------------------------------------------------------------------------------
        internal static void ApplyRectangle(Bitmap bitmap, Rectangle rect, int targetAlpha)
        {
            EditBitmapPixels(bitmap, pixels =>
            {
                var clipped = Rectangle.Intersect(rect, new Rectangle(0, 0, pixels.Width, pixels.Height));
                for (var y = clipped.Top; y < clipped.Bottom; y++)
                {
                    for (var x = clipped.Left; x < clipped.Right; x++)
                    {
                        pixels.SetAlpha(x, y, targetAlpha);
                    }
                }
            });
        }

        //-------------------------------------------------------------------------------
        // 指定した形とサイズの消しゴムを一点に押す処理
        //-------------------------------------------------------------------------------
        internal static void ApplyBrush(Bitmap bitmap, Point point, int size, BrushShape shape, int targetAlpha)
        {
            ApplyBrushLine(bitmap, point, point, size, shape, targetAlpha);
        }

        //-------------------------------------------------------------------------------
        // ブラシの左上と大きさを画像座標で取得する処理
        //-------------------------------------------------------------------------------
        internal static Rectangle GetBrushBounds(Point point, int size)
        {
            if (size < 1 || size > 200) throw new ArgumentOutOfRangeException(nameof(size));
            return new Rectangle(point.X - size / 2, point.Y - size / 2, size, size);
        }

        //-------------------------------------------------------------------------------
        // 一度のロックで始点から終点までブラシを補間して途切れなく塗る処理
        //-------------------------------------------------------------------------------
        internal static void ApplyBrushLine(Bitmap bitmap, Point from, Point to, int size, BrushShape shape, int targetAlpha)
        {
            GetBrushBounds(from, size);
            EditBitmapPixels(bitmap, pixels =>
            {
                var dx = (double)to.X - from.X;
                var dy = (double)to.Y - from.Y;
                var steps = Math.Max(1, (int)Math.Ceiling(Math.Sqrt(dx * dx + dy * dy)));
                for (var step = 0; step <= steps; step++)
                {
                    var point = new Point((int)Math.Round(from.X + dx * step / steps),
                        (int)Math.Round(from.Y + dy * step / steps));
                    StampBrush(pixels, point, size, shape, targetAlpha);
                }
            });
        }

        //-------------------------------------------------------------------------------
        // 画像内に重なるブラシの画素だけを四角または円の判定で塗る処理
        //-------------------------------------------------------------------------------
        private static void StampBrush(PixelBuffer pixels, Point point, int size, BrushShape shape, int targetAlpha)
        {
            var bounds = GetBrushBounds(point, size);
            var clipped = Rectangle.Intersect(bounds, new Rectangle(0, 0, pixels.Width, pixels.Height));
            var radius = size / 2d;
            for (var y = clipped.Top; y < clipped.Bottom; y++)
            {
                for (var x = clipped.Left; x < clipped.Right; x++)
                {
                    var dx = x - bounds.Left + 0.5 - radius;
                    var dy = y - bounds.Top + 0.5 - radius;
                    if (shape == BrushShape.Circle && size > 2 && dx * dx + dy * dy > radius * radius) continue;
                    pixels.SetAlpha(x, y, targetAlpha);
                }
            }
        }

        //-------------------------------------------------------------------------------
        // 画像内に切り詰めた範囲を画素と解像度を保つ32bit ARGB画像へ切り出す処理
        //-------------------------------------------------------------------------------
        internal static Bitmap CropBitmap(Bitmap source, Rectangle rect)
        {
            var left = Math.Max(0L, rect.X);
            var top = Math.Max(0L, rect.Y);
            var right = Math.Min(source.Width, (long)rect.X + rect.Width);
            var bottom = Math.Min(source.Height, (long)rect.Y + rect.Height);
            if (right <= left || bottom <= top)
                throw new ArgumentException("切り抜く範囲が画像内にありません。", nameof(rect));

            var clipped = new Rectangle((int)left, (int)top, (int)(right - left), (int)(bottom - top));
            var result = new Bitmap(clipped.Width, clipped.Height, PixelFormat.Format32bppArgb);
            try
            {
                result.SetResolution(source.HorizontalResolution, source.VerticalResolution);
                var sourceData = source.LockBits(clipped, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
                try
                {
                    var targetData = result.LockBits(new Rectangle(Point.Empty, result.Size), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
                    try
                    {
                        var row = new byte[checked(clipped.Width * 4)];
                        for (var y = 0; y < clipped.Height; y++)
                        {
                            Marshal.Copy(IntPtr.Add(sourceData.Scan0, y * sourceData.Stride), row, 0, row.Length);
                            Marshal.Copy(row, 0, IntPtr.Add(targetData.Scan0, y * targetData.Stride), row.Length);
                        }
                    }
                    finally { result.UnlockBits(targetData); }
                }
                finally { source.UnlockBits(sourceData); }
                return result;
            }
            catch
            {
                result.Dispose();
                throw;
            }
        }

        //-------------------------------------------------------------------------------
        // 透明部分のふちに残った半端なピクセルをなじませる処理
        //-------------------------------------------------------------------------------
        internal static void FinishEdges(Bitmap bitmap)
        {
            using var source = CloneBitmap(bitmap);
            EditBitmapPixels(bitmap, targetPixels =>
            {
                ReadBitmapPixels(source, sourcePixels =>
                {
                    for (var y = 1; y < sourcePixels.Height - 1; y++)
                    {
                        for (var x = 1; x < sourcePixels.Width - 1; x++)
                        {
                            var center = sourcePixels.GetColor(x, y);
                            if (center.A == 0 || !HasTransparentNeighbor(sourcePixels, x, y))
                            {
                                continue;
                            }

                            var alpha = EstimateEdgeAlpha(sourcePixels, x, y);
                            targetPixels.SetAlpha(x, y, alpha);
                        }
                    }
                });
            });
        }

        //-------------------------------------------------------------------------------
        // 主線候補を膨張させた保護マスクを作成する処理
        //-------------------------------------------------------------------------------
        internal static bool[] CreateProtectedLineMask(PixelBuffer pixels, Color sourceColor, int tolerance)
        {
            var sourceLuminance = GetLuminance(sourceColor);
            var lineMask = new bool[pixels.Width * pixels.Height];

            for (var y = 0; y < pixels.Height; y++)
            {
                for (var x = 0; x < pixels.Width; x++)
                {
                    var color = pixels.GetColor(x, y);
                    if (IsProtectedLineCandidate(sourceColor, sourceLuminance, color, tolerance))
                    {
                        lineMask[(y * pixels.Width) + x] = true;
                    }
                }
            }

            var protectedMask = new bool[lineMask.Length];
            for (var y = 0; y < pixels.Height; y++)
            {
                for (var x = 0; x < pixels.Width; x++)
                {
                    if (!lineMask[(y * pixels.Width) + x])
                    {
                        continue;
                    }

                    for (var yy = -LineProtectionRadius; yy <= LineProtectionRadius; yy++)
                    {
                        for (var xx = -LineProtectionRadius; xx <= LineProtectionRadius; xx++)
                        {
                            if ((xx * xx) + (yy * yy) > LineProtectionRadius * LineProtectionRadius)
                            {
                                continue;
                            }

                            var targetX = x + xx;
                            var targetY = y + yy;
                            if (targetX < 0 || targetY < 0 || targetX >= pixels.Width || targetY >= pixels.Height)
                            {
                                continue;
                            }

                            protectedMask[(targetY * pixels.Width) + targetX] = true;
                        }
                    }
                }
            }

            return protectedMask;
        }

        //-------------------------------------------------------------------------------
        // 主線として保護する色かどうかを判定する処理
        //-------------------------------------------------------------------------------
        internal static bool IsProtectedLineCandidate(Color sourceColor, int sourceLuminance, Color targetColor, int tolerance)
        {
            if (targetColor.A <= 32 || IsColorMatch(sourceColor, targetColor, tolerance))
            {
                return false;
            }

            var targetLuminance = GetLuminance(targetColor);
            var maxDelta = Math.Max(
                Math.Abs(sourceColor.R - targetColor.R),
                Math.Max(Math.Abs(sourceColor.G - targetColor.G), Math.Abs(sourceColor.B - targetColor.B)));

            return targetLuminance < 96 ||
                   targetLuminance < sourceLuminance - 35 ||
                   (targetLuminance < 180 && maxDelta > tolerance + 80);
        }

        //-------------------------------------------------------------------------------
        // RGBの各成分が誤差許容範囲内か判定する処理
        //-------------------------------------------------------------------------------
        internal static bool IsColorMatch(Color source, Color target, int tolerance)
        {
            return Math.Abs(source.R - target.R) <= tolerance &&
                   Math.Abs(source.G - target.G) <= tolerance &&
                   Math.Abs(source.B - target.B) <= tolerance;
        }

        //-------------------------------------------------------------------------------
        // 色の明るさを算出する処理
        //-------------------------------------------------------------------------------
        internal static int GetLuminance(Color color)
        {
            return (int)Math.Round((color.R * 0.299) + (color.G * 0.587) + (color.B * 0.114));
        }

        //-------------------------------------------------------------------------------
        // Bitmap を 32bit ARGB の配列として編集する処理
        //-------------------------------------------------------------------------------
        internal static void EditBitmapPixels(Bitmap bitmap, Action<PixelBuffer> editAction)
        {
            var rect = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
            var data = bitmap.LockBits(rect, ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb);
            try
            {
                var buffer = new byte[Math.Abs(data.Stride) * bitmap.Height];
                Marshal.Copy(data.Scan0, buffer, 0, buffer.Length);
                editAction(new PixelBuffer(buffer, bitmap.Width, bitmap.Height, data.Stride));
                Marshal.Copy(buffer, 0, data.Scan0, buffer.Length);
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }

        //-------------------------------------------------------------------------------
        // Bitmap を 32bit ARGB の配列として読み取る処理
        //-------------------------------------------------------------------------------
        internal static void ReadBitmapPixels(Bitmap bitmap, Action<PixelBuffer> readAction)
        {
            var rect = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
            var data = bitmap.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var buffer = new byte[Math.Abs(data.Stride) * bitmap.Height];
                Marshal.Copy(data.Scan0, buffer, 0, buffer.Length);
                readAction(new PixelBuffer(buffer, bitmap.Width, bitmap.Height, data.Stride));
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }

        //-------------------------------------------------------------------------------
        // 透明ピクセルに隣接しているかを判定する処理
        //-------------------------------------------------------------------------------
        internal static bool HasTransparentNeighbor(PixelBuffer pixels, int x, int y)
        {
            for (var yy = -1; yy <= 1; yy++)
            {
                for (var xx = -1; xx <= 1; xx++)
                {
                    if (xx == 0 && yy == 0)
                    {
                        continue;
                    }

                    if (pixels.GetAlpha(x + xx, y + yy) == 0)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        //-------------------------------------------------------------------------------
        // ふちのピクセルに設定する不透明度を算出する処理
        //-------------------------------------------------------------------------------
        internal static int EstimateEdgeAlpha(PixelBuffer pixels, int x, int y)
        {
            var transparentNeighbors = 0;
            for (var yy = -1; yy <= 1; yy++)
            {
                for (var xx = -1; xx <= 1; xx++)
                {
                    if (xx == 0 && yy == 0)
                    {
                        continue;
                    }

                    if (pixels.GetAlpha(x + xx, y + yy) == 0)
                    {
                        transparentNeighbors++;
                    }
                }
            }

            return Math.Clamp(255 - (transparentNeighbors * 32), 0, 255);
        }

        //-------------------------------------------------------------------------------
        // 元画像を編集用の32bit ARGB画像へ複製する処理
        //-------------------------------------------------------------------------------
        internal static Bitmap CloneBitmap(Image source)
        {
            var bitmap = new Bitmap(source.Width, source.Height, PixelFormat.Format32bppArgb);
            using var graphics = Graphics.FromImage(bitmap);
            graphics.DrawImage(source, 0, 0, source.Width, source.Height);
            return bitmap;
        }

        //-------------------------------------------------------------------------------
        // 画像の画素配列を座標で読み書きする構造体
        //-------------------------------------------------------------------------------
        internal readonly struct PixelBuffer(byte[] buffer, int width, int height, int stride)
        {
            public int Width { get; } = width;

            public int Height { get; } = height;

            //-------------------------------------------------------------------------------
            // 指定座標の色を取得する処理
            //-------------------------------------------------------------------------------
            public Color GetColor(int x, int y)
            {
                var offset = GetOffset(x, y);
                return Color.FromArgb(buffer[offset + 3], buffer[offset + 2], buffer[offset + 1], buffer[offset]);
            }

            //-------------------------------------------------------------------------------
            // 指定座標の不透明度を取得する処理
            //-------------------------------------------------------------------------------
            public int GetAlpha(int x, int y)
            {
                return buffer[GetOffset(x, y) + 3];
            }

            //-------------------------------------------------------------------------------
            // 指定座標の不透明度を設定する処理
            //-------------------------------------------------------------------------------
            public void SetAlpha(int x, int y, int alpha)
            {
                buffer[GetOffset(x, y) + 3] = (byte)Math.Clamp(alpha, 0, 255);
            }

            //-------------------------------------------------------------------------------
            // 指定座標の色が基準色の誤差許容範囲内か判定する処理
            //-------------------------------------------------------------------------------
            public bool IsColorMatch(int x, int y, Color source, int tolerance)
            {
                var offset = GetOffset(x, y);
                return Math.Abs(buffer[offset + 2] - source.R) <= tolerance &&
                       Math.Abs(buffer[offset + 1] - source.G) <= tolerance &&
                       Math.Abs(buffer[offset] - source.B) <= tolerance;
            }

            //-------------------------------------------------------------------------------
            // 指定座標の配列位置を取得する処理
            //-------------------------------------------------------------------------------
            private int GetOffset(int x, int y)
            {
                return (y * Math.Abs(stride)) + (x * 4);
            }
        }

        //-------------------------------------------------------------------------------
        // 指定された画像ファイルを編集用のBitmapとして読み込む処理
        //-------------------------------------------------------------------------------
        internal static Bitmap LoadBitmapFromFile(string filePath)
        {
            if (!IsSupportedImageFile(filePath))
            {
                throw new NotSupportedException("対応していない画像形式です。");
            }

            try
            {
                using var source = new Bitmap(filePath);
                return CloneBitmap(source);
            }
            catch when (ShouldTryWindowsImageCodec(filePath))
            {
                return LoadBitmapWithWindowsImageCodec(filePath);
            }
        }

        //-------------------------------------------------------------------------------
        // 対応している画像拡張子かどうかを判定する処理
        //-------------------------------------------------------------------------------
        internal static bool IsSupportedImageFile(string filePath)
        {
            var extension = Path.GetExtension(filePath);
            return SupportedImageExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
        }

        //-------------------------------------------------------------------------------
        // System.Drawingで読み込めない場合にWindows画像コーデックを試すか判定する処理
        //-------------------------------------------------------------------------------
        internal static bool ShouldTryWindowsImageCodec(string filePath)
        {
            var extension = Path.GetExtension(filePath);
            return SupportedImageExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase);
        }

        //-------------------------------------------------------------------------------
        // Windows画像コーデックを使って画像ファイルをBitmapとして読み込む処理
        //-------------------------------------------------------------------------------
        internal static Bitmap LoadBitmapWithWindowsImageCodec(string filePath)
        {
            using var stream = File.OpenRead(filePath);
            var decoder = System.Windows.Media.Imaging.BitmapDecoder.Create(
                stream,
                System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,
                System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);

            var frame = decoder.Frames[0];
            var converted = new System.Windows.Media.Imaging.FormatConvertedBitmap();
            converted.BeginInit();
            converted.Source = frame;
            converted.DestinationFormat = System.Windows.Media.PixelFormats.Bgra32;
            converted.EndInit();
            converted.Freeze();

            var width = converted.PixelWidth;
            var height = converted.PixelHeight;
            var stride = width * 4;
            var pixels = new byte[stride * height];
            converted.CopyPixels(pixels, stride, 0);

            var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            if (converted.DpiX > 0 && converted.DpiY > 0)
            {
                bitmap.SetResolution((float)converted.DpiX, (float)converted.DpiY);
            }

            var rect = new Rectangle(0, 0, width, height);
            var data = bitmap.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            try
            {
                Marshal.Copy(pixels, 0, data.Scan0, pixels.Length);
            }
            finally
            {
                bitmap.UnlockBits(data);
            }

            return bitmap;
        }

        //-------------------------------------------------------------------------------
        // ドロップされたパスから変換対象の画像と出力先の基準フォルダを集める処理
        //-------------------------------------------------------------------------------
        internal static (string FilePath, string BaseDirectory)[] CollectConversionTargets(string[] droppedPaths, bool recursive = false)
        {
            var targets = new List<(string FilePath, string BaseDirectory)>();
            var seenFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var inputPath in droppedPaths)
            {
                var path = Path.GetFullPath(inputPath);
                if (Directory.Exists(path))
                {
                    foreach (var file in Directory.EnumerateFiles(path, "*", recursive ? SearchOption.AllDirectories : SearchOption.TopDirectoryOnly).Where(IsSupportedImageFile))
                    {
                        if (seenFiles.Add(file))
                        {
                            targets.Add((file, path));
                        }
                    }

                    continue;
                }

                if (File.Exists(path) && IsSupportedImageFile(path) && seenFiles.Add(path))
                {
                    targets.Add((path, Path.GetDirectoryName(path) ?? string.Empty));
                }
            }

            return targets.OrderBy(target => target.FilePath, StringComparer.CurrentCultureIgnoreCase).ToArray();
        }

        //-------------------------------------------------------------------------------
        // 変換形式に対応する表示名を取得する処理
        //-------------------------------------------------------------------------------
        internal static string GetFormatLabel(ImageConvertFormat format)
        {
            return format switch
            {
                ImageConvertFormat.Png => "PNG",
                ImageConvertFormat.Jpeg => "JPEG",
                ImageConvertFormat.Bmp => "BMP",
                _ => format.ToString()
            };
        }

        //-------------------------------------------------------------------------------
        // 変換形式と同一形式とみなす拡張子の一覧を取得する処理
        //-------------------------------------------------------------------------------
        internal static string[] GetFormatExtensions(ImageConvertFormat format)
        {
            return format switch
            {
                ImageConvertFormat.Png => [".png"],
                ImageConvertFormat.Jpeg => [".jpg", ".jpeg", ".jfif"],
                ImageConvertFormat.Bmp => [".bmp"],
                _ => []
            };
        }

        //-------------------------------------------------------------------------------
        // 変換形式の保存時に使用する拡張子を取得する処理
        //-------------------------------------------------------------------------------
        internal static string GetFormatSaveExtension(ImageConvertFormat format)
        {
            return format switch
            {
                ImageConvertFormat.Png => ".png",
                ImageConvertFormat.Jpeg => ".jpg",
                ImageConvertFormat.Bmp => ".bmp",
                _ => ".png"
            };
        }

        //-------------------------------------------------------------------------------
        // 指定形式でBitmapをファイルへ保存する処理（JPEG/BMPは透過部分を白で合成）
        //-------------------------------------------------------------------------------
        internal static void SaveBitmapAsFormat(Bitmap bitmap, string filePath, ImageConvertFormat format)
        {
            switch (format)
            {
                case ImageConvertFormat.Jpeg:
                {
                    using var opaqueBitmap = CreateOpaqueBitmap(bitmap);
                    SaveJpeg(opaqueBitmap, filePath);
                    break;
                }
                case ImageConvertFormat.Bmp:
                {
                    using var opaqueBitmap = CreateOpaqueBitmap(bitmap);
                    opaqueBitmap.Save(filePath, ImageFormat.Bmp);
                    break;
                }
                default:
                    bitmap.Save(filePath, ImageFormat.Png);
                    break;
            }
        }

        //-------------------------------------------------------------------------------
        // 透過部分を白背景に合成した不透明Bitmapを作成する処理
        //-------------------------------------------------------------------------------
        internal static Bitmap CreateOpaqueBitmap(Bitmap source)
        {
            var result = new Bitmap(source.Width, source.Height, PixelFormat.Format24bppRgb);
            result.SetResolution(source.HorizontalResolution, source.VerticalResolution);

            using var graphics = Graphics.FromImage(result);
            graphics.Clear(Color.White);
            graphics.DrawImage(source, new Rectangle(0, 0, source.Width, source.Height));
            return result;
        }

        //-------------------------------------------------------------------------------
        // 品質指定付きでJPEG保存する処理
        //-------------------------------------------------------------------------------
        internal static void SaveJpeg(Bitmap bitmap, string filePath)
        {
            var encoder = ImageCodecInfo.GetImageEncoders().FirstOrDefault(codec => codec.FormatID == ImageFormat.Jpeg.Guid);
            if (encoder is null)
            {
                bitmap.Save(filePath, ImageFormat.Jpeg);
                return;
            }

            using var parameters = new EncoderParameters(1);
            parameters.Param[0] = new EncoderParameter(Encoder.Quality, 90L);
            bitmap.Save(filePath, encoder, parameters);
        }

        //-------------------------------------------------------------------------------
        // 既存ファイルと重複しない保存先パスを作成する処理
        //-------------------------------------------------------------------------------
        internal static string CreateAvailableSavePath(string sourcePath, string outputDirectory, string extension)
        {
            var baseName = Path.GetFileNameWithoutExtension(sourcePath);
            var basePath = Path.Combine(outputDirectory, $"{baseName}{extension}");
            if (!File.Exists(basePath))
            {
                return basePath;
            }

            for (var index = 1; ; index++)
            {
                var candidate = Path.Combine(outputDirectory, $"{baseName}_{index}{extension}");
                if (!File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        //-------------------------------------------------------------------------------
        // ピクセルの境界を保ったまま指定倍率のBitmapを作成する処理
        //-------------------------------------------------------------------------------
        internal static Bitmap CreateScaledBitmap(Bitmap source, float zoom)
        {
            var width = Math.Max(1, (int)Math.Round(source.Width * zoom));
            var height = Math.Max(1, (int)Math.Round(source.Height * zoom));
            var scaledBitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            scaledBitmap.SetResolution(source.HorizontalResolution, source.VerticalResolution);

            var sourceRect = new Rectangle(0, 0, source.Width, source.Height);
            var targetRect = new Rectangle(0, 0, width, height);
            var sourceData = source.LockBits(sourceRect, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var targetData = scaledBitmap.LockBits(targetRect, ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);

            try
            {
                unsafe
                {
                    var sourceBase = (byte*)sourceData.Scan0;
                    var targetBase = (byte*)targetData.Scan0;

                    for (var y = 0; y < height; y++)
                    {
                        var sourceY = Math.Min(source.Height - 1, (int)(y / zoom));
                        var sourceRow = sourceBase + (sourceY * sourceData.Stride);
                        var targetRow = targetBase + (y * targetData.Stride);

                        for (var x = 0; x < width; x++)
                        {
                            var sourceX = Math.Min(source.Width - 1, (int)(x / zoom));
                            var sourceOffset = sourceX * 4;
                            var targetOffset = x * 4;
                            targetRow[targetOffset] = sourceRow[sourceOffset];
                            targetRow[targetOffset + 1] = sourceRow[sourceOffset + 1];
                            targetRow[targetOffset + 2] = sourceRow[sourceOffset + 2];
                            targetRow[targetOffset + 3] = sourceRow[sourceOffset + 3];
                        }
                    }
                }
            }
            finally
            {
                source.UnlockBits(sourceData);
                scaledBitmap.UnlockBits(targetData);
            }

            return scaledBitmap;
        }
    }

    internal sealed class ConversionResult
    {
        internal int ConvertedCount { get; set; }
        internal int SkippedCount { get; set; }
        internal List<string> FailedFiles { get; } = [];
        internal List<string> OutputFiles { get; } = [];
        internal List<string> Errors { get; } = [];
    }
}
