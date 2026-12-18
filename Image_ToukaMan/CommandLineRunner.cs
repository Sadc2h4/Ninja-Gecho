using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;

namespace Image_ToukaMan
{
    internal static class CommandLineRunner
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
            WriteIndented = true
        };

        //-------------------------------------------------------------------------------
        // 親プロセスのコンソールへ接続するWindows API
        //-------------------------------------------------------------------------------
        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AttachConsole(int processId);

        //-------------------------------------------------------------------------------
        // Consoleの初期化前に標準出力ハンドルを取得するWindows API
        //-------------------------------------------------------------------------------
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetStdHandle(int standardHandle);

        //-------------------------------------------------------------------------------
        // Consoleの初期化前にファイルやパイプへのリダイレクトを識別するWindows API
        //-------------------------------------------------------------------------------
        [DllImport("kernel32.dll")]
        private static extern uint GetFileType(IntPtr handle);

        //-------------------------------------------------------------------------------
        // WinExeでもリダイレクトを維持し、親コンソールとUTF-8出力を準備する処理
        //-------------------------------------------------------------------------------
        private static void InitializeConsole()
        {
            // Console.IsOutputRedirectedを先に呼ぶと未接続のハンドルがキャッシュされるため、
            // 同等のネイティブ判定をConsoleへ最初に触れる前に行う。
            var outputType = GetFileType(GetStdHandle(-11));
            if (outputType != 1 && outputType != 3) AttachConsole(-1);
            try { Console.OutputEncoding = new UTF8Encoding(false); }
            catch (IOException) { }
            catch (System.Security.SecurityException) { }
            // コンソール未接続時にコードページ変更が拒否されてもパイプはUTF-8にする。
            Console.SetOut(new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true });
            Console.SetError(new StreamWriter(Console.OpenStandardError(), new UTF8Encoding(false)) { AutoFlush = true });
        }

        //-------------------------------------------------------------------------------
        // アセンブリからMajor.Minor.Build形式のバージョンを取得する処理
        //-------------------------------------------------------------------------------
        private static string GetVersion()
        {
            var version = typeof(CommandLineRunner).Assembly.GetName().Version!;
            return $"{version.Major}.{version.Minor}.{version.Build}";
        }

        //-------------------------------------------------------------------------------
        // GUIを初期化せずコマンドを実行し、結果と終了コードを返す処理
        //-------------------------------------------------------------------------------
        internal static int Run(string[] args)
        {
            InitializeConsole();
            var json = args.Contains("--json", StringComparer.Ordinal);
            var command = args.Length > 0 ? args[0].ToLowerInvariant() : "";
            try
            {
                if (command is "--help" or "-h" or "/?" or "help" or "--version")
                {
                    if (args.Skip(1).Any(arg => arg != "--json") || args.Count(arg => arg == "--json") > 1)
                        throw new UsageException("使い方またはバージョン表示に未知の引数が指定されました。");
                    var message = command == "--version" ? $"Ninja_Gecho {GetVersion()}" : GetHelpText();
                    WriteResult(json, new { command, success = true, text = message }, message);
                    return 0;
                }
                var options = ParseOptions(command, args.Skip(1).ToArray());
                return command switch
                {
                    "convert" => RunConvert(options, json),
                    "transparent" => RunTransparent(options, json),
                    "resize" => RunResize(options, json),
                    "crop" => RunCrop(options, json),
                    "info" => RunInfo(options, json),
                    _ => throw new UsageException($"未知のコマンドです: {command}")
                };
            }
            catch (Exception ex)
            {
                var isUsageError = ex is UsageException;
                var message = ex.Message + (isUsageError ? "\nNinja_Gecho.exe --help で使い方を確認できます。" : "");
                if (json) Console.WriteLine(JsonSerializer.Serialize(new { command, success = false, error = message }, JsonOptions));
                else Console.Error.WriteLine(message);
                return isUsageError ? 2 : 1;
            }
        }

        //-------------------------------------------------------------------------------
        // コマンドごとのオプション、値不足、重複指定を検証する処理
        //-------------------------------------------------------------------------------
        private static Options ParseOptions(string command, string[] args)
        {
            string[] values = command switch
            {
                "convert" => ["--format", "--out"],
                "transparent" => ["--out", "--mode", "--point", "--color", "--rect", "--tolerance", "--alpha"],
                "resize" => ["--out", "--scale"],
                "crop" => ["--out", "--rect"],
                "info" => [],
                _ => throw new UsageException($"未知のコマンドです: {command}")
            };
            string[] flags = command switch
            {
                "convert" => ["--recursive", "--overwrite", "--json"],
                "transparent" => ["--corners", "--finish", "--overwrite", "--json"],
                "resize" or "crop" => ["--overwrite", "--json"],
                _ => ["--json"]
            };
            var options = new Options();
            for (var i = 0; i < args.Length; i++)
            {
                var arg = args[i];
                if (!arg.StartsWith('-')) { options.Inputs.Add(arg); continue; }
                if (!values.Contains(arg) && !flags.Contains(arg)) throw new UsageException($"未知のオプションです: {arg}");
                if (options.Values.ContainsKey(arg) && !(command == "transparent" && (arg is "--point" or "--rect")))
                    throw new UsageException($"オプションが重複しています: {arg}");
                var value = "";
                if (values.Contains(arg))
                {
                    if (++i >= args.Length || args[i].StartsWith("--") || string.IsNullOrWhiteSpace(args[i]))
                        throw new UsageException($"オプションの値が不足しています: {arg}");
                    value = args[i];
                }
                if (!options.Values.TryGetValue(arg, out var list)) options.Values[arg] = list = [];
                list.Add(value);
            }
            if (options.Inputs.Count == 0 || (command != "convert" && options.Inputs.Count != 1))
                throw new UsageException(command == "convert" ? "入力ファイルまたはフォルダを1つ以上指定してください。" : "入力画像を1つ指定してください。");
            return options;
        }

        //-------------------------------------------------------------------------------
        // 入力を正規化して共通変換処理を呼び、部分失敗も結果へ反映する処理
        //-------------------------------------------------------------------------------
        private static int RunConvert(Options options, bool json)
        {
            var format = options.Get("--format")?.ToLowerInvariant() switch
            {
                "png" => ImageConvertFormat.Png,
                "jpg" or "jpeg" => ImageConvertFormat.Jpeg,
                "bmp" => ImageConvertFormat.Bmp,
                _ => throw new UsageException("--format に png / jpeg / bmp を指定してください。")
            };
            var targets = new List<(string FilePath, string BaseDirectory)>();
            var failures = new List<string>();
            var errors = new List<string>();
            foreach (var input in options.Inputs)
            {
                var path = Path.GetFullPath(input);
                try
                {
                    if (!Directory.Exists(path) && (!File.Exists(path) || !ImageProcessor.IsSupportedImageFile(path)))
                        throw new IOException($"対応画像またはフォルダが見つかりません: {path}");
                    targets.AddRange(ImageProcessor.CollectConversionTargets([path], options.Has("--recursive")));
                }
                catch (Exception ex) { failures.Add(path); errors.Add(ex.Message); }
            }
            if (targets.Count == 0 && failures.Count == 0) throw new IOException("変換対象の画像が見つかりませんでした。");
            var result = ImageProcessor.ConvertFiles(targets.DistinctBy(target => target.FilePath, StringComparer.OrdinalIgnoreCase).ToArray(),
                format, options.Get("--out"), options.Has("--overwrite"));
            result.FailedFiles.AddRange(failures);
            result.Errors.AddRange(errors);
            var success = result.FailedFiles.Count == 0;
            foreach (var error in result.Errors) Console.Error.WriteLine(error);
            WriteResult(json, new { command = "convert", success, format = ImageProcessor.GetFormatLabel(format),
                converted = result.ConvertedCount, skipped = result.SkippedCount, failed = result.FailedFiles, outputs = result.OutputFiles },
                $"変換: {result.ConvertedCount} 件 / スキップ: {result.SkippedCount} 件 / 失敗: {result.FailedFiles.Count} 件" +
                (result.OutputFiles.Count > 0 ? "\n" + string.Join("\n", result.OutputFiles) : ""));
            return success ? 0 : 1;
        }

        //-------------------------------------------------------------------------------
        // 起点と四角形を検証し、透過・範囲編集・フィニッシュの順に適用する処理
        //-------------------------------------------------------------------------------
        private static int RunTransparent(Options options, bool json)
        {
            var mode = options.Get("--mode") ?? "fill";
            if (mode is not "fill" and not "protected" and not "color") throw new UsageException("--mode は fill / protected / color を指定してください。");
            var tolerance = ParseInteger(options.Get("--tolerance") ?? "0", "--tolerance", 0, 255);
            var alpha = ParseInteger(options.Get("--alpha") ?? "0", "--alpha", 0, 255);
            Color? sourceColor = null;
            if (options.Get("--color") is string colorText)
            {
                if (mode != "color") throw new UsageException("--color は color モードで指定してください。");
                if (colorText.Length != 7 || colorText[0] != '#' || !int.TryParse(colorText.AsSpan(1), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var rgb))
                    throw new UsageException("--color は #RRGGBB で指定してください。");
                sourceColor = Color.FromArgb(255, (rgb >> 16) & 255, (rgb >> 8) & 255, rgb & 255);
            }
            var input = ResolveInputImage(options.Inputs[0]);
            using var bitmap = ImageProcessor.LoadBitmapFromFile(input);
            var points = options.All("--point").Select(value => ParseCoordinates(value, 2, "--point"))
                .Select(value => new Point(value[0], value[1])).ToList();
            var rectangles = options.All("--rect").Select(value => ParseCoordinates(value, 4, "--rect"))
                .Select(value => new Rectangle(value[0], value[1], value[2], value[3])).ToList();
            if (options.Has("--corners") || (points.Count == 0 && sourceColor is null && rectangles.Count == 0))
                points.AddRange([new Point(0, 0), new Point(bitmap.Width - 1, 0), new Point(0, bitmap.Height - 1), new Point(bitmap.Width - 1, bitmap.Height - 1)]);
            foreach (var point in points)
                if (point.X < 0 || point.Y < 0 || point.X >= bitmap.Width || point.Y >= bitmap.Height)
                    throw new UsageException($"起点が画像の範囲外です: {point.X},{point.Y}");
            foreach (var rect in rectangles)
                if (rect.X < 0 || rect.Y < 0 || rect.Width <= 0 || rect.Height <= 0 || (long)rect.X + rect.Width > bitmap.Width || (long)rect.Y + rect.Height > bitmap.Height)
                    throw new UsageException("四角形は画像内の座標と正の幅・高さを指定してください。");
            var output = GetOutputPath(options, input, "_transparent");
            var before = ReadAlphas(bitmap);
            foreach (var point in points)
            {
                var color = bitmap.GetPixel(point.X, point.Y);
                if (color.A == 0) continue;
                switch (mode)
                {
                    case "fill": ImageProcessor.FloodFill(bitmap, point, alpha, tolerance); break;
                    case "protected": ImageProcessor.ProtectedFloodFill(bitmap, point, alpha, tolerance); break;
                    case "color": ImageProcessor.ApplyColorSelection(bitmap, color, alpha, tolerance); break;
                }
            }
            if (sourceColor is Color source) ImageProcessor.ApplyColorSelection(bitmap, source, alpha, tolerance);
            foreach (var rect in rectangles) ImageProcessor.ApplyRectangle(bitmap, rect, alpha);
            if (options.Has("--finish")) ImageProcessor.FinishEdges(bitmap);
            var after = ReadAlphas(bitmap);
            var changedPixels = before.Where((value, index) => value != after[index]).LongCount();
            SavePng(bitmap, output, options.Has("--overwrite"));
            WriteResult(json, new { command = "transparent", success = true, input, output, width = bitmap.Width, height = bitmap.Height, changedPixels },
                $"透過処理が完了しました: {output}\n{bitmap.Width} x {bitmap.Height} / 変更: {changedPixels} ピクセル");
            return 0;
        }

        //-------------------------------------------------------------------------------
        // 指定倍率でピクセル境界を保つ拡大縮小を行ってPNG保存する処理
        //-------------------------------------------------------------------------------
        private static int RunResize(Options options, bool json)
        {
            var scale = ParseInteger(options.Get("--scale") ?? "", "--scale", 1, 1000);
            var input = ResolveInputImage(options.Inputs[0]);
            var output = GetOutputPath(options, input, $"_{scale}percent");
            using var source = ImageProcessor.LoadBitmapFromFile(input);
            using var bitmap = ImageProcessor.CreateScaledBitmap(source, scale / 100f);
            SavePng(bitmap, output, options.Has("--overwrite"));
            WriteResult(json, new { command = "resize", success = true, input, output, width = bitmap.Width, height = bitmap.Height },
                $"拡大縮小が完了しました: {output}\n{bitmap.Width} x {bitmap.Height}");
            return 0;
        }

        //-------------------------------------------------------------------------------
        // 指定範囲が画像内であることを確認して切り抜いた画像をPNG保存する処理
        //-------------------------------------------------------------------------------
        private static int RunCrop(Options options, bool json)
        {
            var coordinates = ParseCoordinates(options.Get("--rect") ?? throw new UsageException("--rect は必須です。"), 4, "--rect");
            var rect = new Rectangle(coordinates[0], coordinates[1], coordinates[2], coordinates[3]);
            var input = ResolveInputImage(options.Inputs[0]);
            using var source = ImageProcessor.LoadBitmapFromFile(input);
            if (rect.X < 0 || rect.Y < 0 || rect.Width <= 0 || rect.Height <= 0 ||
                (long)rect.X + rect.Width > source.Width || (long)rect.Y + rect.Height > source.Height)
                throw new UsageException("四角形は画像内の座標と正の幅・高さを指定してください。");
            var output = GetOutputPath(options, input, "_crop");
            using var bitmap = ImageProcessor.CropBitmap(source, rect);
            SavePng(bitmap, output, options.Has("--overwrite"));
            WriteResult(json, new { command = "crop", success = true, input, output, x = rect.X, y = rect.Y, width = bitmap.Width, height = bitmap.Height },
                $"切り抜きが完了しました: {output}\n{bitmap.Width} x {bitmap.Height}");
            return 0;
        }

        //-------------------------------------------------------------------------------
        // 完全透過と半透明の画素数を集計して画像情報を表示する処理
        //-------------------------------------------------------------------------------
        private static int RunInfo(Options options, bool json)
        {
            var input = ResolveInputImage(options.Inputs[0]);
            using var bitmap = ImageProcessor.LoadBitmapFromFile(input);
            long transparentPixels = 0, semiTransparentPixels = 0;
            ImageProcessor.ReadBitmapPixels(bitmap, pixels =>
            {
                for (var y = 0; y < pixels.Height; y++)
                    for (var x = 0; x < pixels.Width; x++)
                    {
                        var alpha = pixels.GetAlpha(x, y);
                        if (alpha == 0) transparentPixels++;
                        else if (alpha < 255) semiTransparentPixels++;
                    }
            });
            var hasTransparency = transparentPixels + semiTransparentPixels > 0;
            WriteResult(json, new { command = "info", success = true, input, width = bitmap.Width, height = bitmap.Height,
                transparentPixels, semiTransparentPixels, hasTransparency },
                $"{input}\n幅: {bitmap.Width} / 高さ: {bitmap.Height}\n完全透過: {transparentPixels} / 半透明: {semiTransparentPixels}\n透過ピクセル: {(hasTransparency ? "あり" : "なし")}");
            return 0;
        }

        //-------------------------------------------------------------------------------
        // 入力画像のパスを絶対パスへ正規化し、存在と対応形式を確認する処理
        //-------------------------------------------------------------------------------
        private static string ResolveInputImage(string input)
        {
            var path = Path.GetFullPath(input);
            if (!File.Exists(path)) throw new IOException($"入力画像が見つかりません: {path}");
            if (!ImageProcessor.IsSupportedImageFile(path)) throw new IOException($"対応していない画像形式です: {path}");
            return path;
        }

        //-------------------------------------------------------------------------------
        // 処理前後の比較用にアルファ値を読み取る処理
        //-------------------------------------------------------------------------------
        private static byte[] ReadAlphas(Bitmap bitmap)
        {
            var alphas = new byte[checked(bitmap.Width * bitmap.Height)];
            ImageProcessor.ReadBitmapPixels(bitmap, pixels =>
            {
                for (var y = 0; y < pixels.Height; y++)
                    for (var x = 0; x < pixels.Width; x++) alphas[y * pixels.Width + x] = (byte)pixels.GetAlpha(x, y);
            });
            return alphas;
        }

        //-------------------------------------------------------------------------------
        // 数値オプションが指定範囲内の整数であることを検証する処理
        //-------------------------------------------------------------------------------
        private static int ParseInteger(string value, string name, int min, int max)
        {
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) || number < min || number > max)
                throw new UsageException($"{name} は {min}〜{max} の整数で指定してください。");
            return number;
        }

        //-------------------------------------------------------------------------------
        // カンマ区切りの座標と寸法を整数へ変換する処理
        //-------------------------------------------------------------------------------
        private static int[] ParseCoordinates(string value, int count, string name)
        {
            var parts = value.Split(',');
            if (parts.Length != count) throw new UsageException($"{name} はカンマ区切りで {count} 個の整数を指定してください。");
            return parts.Select(part => ParseInteger(part, name, int.MinValue, int.MaxValue)).ToArray();
        }

        //-------------------------------------------------------------------------------
        // 出力PNGの絶対パスを決定して既存ファイルへの意図しない上書きを防ぐ処理
        //-------------------------------------------------------------------------------
        private static string GetOutputPath(Options options, string input, string suffix)
        {
            var output = Path.GetFullPath(options.Get("--out") ?? Path.Combine(Path.GetDirectoryName(input)!, Path.GetFileNameWithoutExtension(input) + suffix + ".png"));
            if (!string.Equals(Path.GetExtension(output), ".png", StringComparison.OrdinalIgnoreCase))
                throw new UsageException("--out の出力ファイルは .png を指定してください。");
            if (File.Exists(output) && !options.Has("--overwrite")) throw new IOException($"出力先が既に存在します。上書きする場合は --overwrite を指定してください: {output}");
            return output;
        }

        //-------------------------------------------------------------------------------
        // 上書き指定がない場合は作成を排他的に行い、共通画像処理でPNGを保存する処理
        //-------------------------------------------------------------------------------
        private static void SavePng(Bitmap bitmap, string output, bool overwrite)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            ImageProcessor.SavePng(bitmap, output, overwrite);
        }

        //-------------------------------------------------------------------------------
        // JSON指定時は標準出力に単一のオブジェクトだけを書き出す処理
        //-------------------------------------------------------------------------------
        private static void WriteResult(bool json, object result, string message)
        {
            Console.WriteLine(json ? JsonSerializer.Serialize(result, JsonOptions) : message);
        }

        //-------------------------------------------------------------------------------
        // 全コマンドの日本語ヘルプと実行例を作成する処理
        //-------------------------------------------------------------------------------
        private static string GetHelpText()
        {
            return $"Ninja_Gecho {GetVersion()} - 画像の透過・拡張子変換ツール\n" + """
                引数なしで起動すると GUI が開きます。
                既存の対応画像ファイルを1つ指定しても GUI で開きます。

                Ninja_Gecho.exe --help | -h | /? | help
                    使い方を表示します。
                Ninja_Gecho.exe --version
                    バージョンを表示します。

                Ninja_Gecho.exe convert <入力...> --format <png|jpeg|bmp> [--out <フォルダ>] [--recursive] [--overwrite] [--json]
                    入力は画像ファイルまたはフォルダを1つ以上指定します。jpg は jpeg の別名です。
                    --out は出力フォルダを指定し、無ければ作成します。
                    省略時は各入力と同じ場所の「変換後_PNG」等へ保存します。
                    --recursive はフォルダ内を再帰的に探します。
                    --overwrite は同名ファイルを上書きします。省略時は _1, _2 の連番です。
                    同形式の画像はスキップします。JPEG/BMP は透過部分を白で合成します。

                Ninja_Gecho.exe transparent <入力画像> [--out <出力.png>] [--mode <fill|protected|color>]
                    [--point <x,y>]... [--corners] [--color <#RRGGBB>] [--rect <x,y,w,h>]...
                    [--tolerance <0-255>] [--alpha <0-255>] [--finish] [--overwrite] [--json]
                    --mode は fill(既定)=連続した同色範囲、protected=主線保護、color=同色全体です。
                    --point は起点または color の基準色の取得位置を複数指定できます。
                    --corners は四隅を起点にします。point/color/rect がない場合の既定動作です。
                    --color は color モードの基準色を #RRGGBB で直接指定します。
                    --rect はモードに関係なく四角形範囲を処理します。複数指定できます。
                    --tolerance は誤差許容度(既定0)、--alpha は処理後の不透明度(既定0)です。
                    --finish は最後にふちをなじませます。
                    処理順は point/corners/color → rect → finish です。
                    完全透過の起点はスキップします。範囲外の座標は引数エラーです。
                    出力は常にPNGです。省略時は入力と同じ場所の <入力名>_transparent.png です。
                    既存の出力先は --overwrite がなければ処理失敗になります。

                Ninja_Gecho.exe resize <入力画像> --scale <パーセント> [--out <出力.png>] [--overwrite] [--json]
                    --scale は1〜1000の整数です。ニアレストネイバーでPNG保存します。
                    出力省略時は入力と同じ場所の <入力名>_<scale>percent.png です。
                    既存の出力先は --overwrite がなければ処理失敗になります。

                Ninja_Gecho.exe crop <入力画像> --rect <x,y,w,h> [--out <出力.png>] [--overwrite] [--json]
                    指定した四角形範囲を切り出してPNG保存します。--rect は必須です。
                    画像からはみ出す範囲や正でない幅・高さは引数エラー(終了コード2)です。
                    出力省略時は入力と同じ場所の <入力名>_crop.png です。
                    既存の出力先は --overwrite がなければ処理失敗になります。

                Ninja_Gecho.exe info <入力画像> [--json]
                    幅・高さ・完全透過と半透明のピクセル数、透過の有無を表示します。

                入力パスは相対・絶対どちらも使えます。オプションは --name value 形式です。
                --json は標準出力にJSONを1オブジェクトだけ出力します。出力パスは絶対パスです。
                終了コード: 0=成功、1=処理失敗(一部失敗を含む)、2=引数エラー。
                cmdで終了を待つ場合: start /wait Ninja_Gecho.exe ...
                PowerShellでは Start-Process -Wait または出力をパイプしてください。

                使用例:
                  Ninja_Gecho.exe convert images --format png --recursive --json
                  Ninja_Gecho.exe transparent input.png --corners --tolerance 10
                  Ninja_Gecho.exe resize input.png --scale 200 --out large.png
                  Ninja_Gecho.exe crop input.png --rect 10,10,100,80 --out crop.png
                """;
        }

        private sealed class Options
        {
            internal List<string> Inputs { get; } = [];
            internal Dictionary<string, List<string>> Values { get; } = new(StringComparer.Ordinal);

            //-------------------------------------------------------------------------------
            // オプションの有無を取得する処理
            //-------------------------------------------------------------------------------
            internal bool Has(string name) => Values.ContainsKey(name);

            //-------------------------------------------------------------------------------
            // 単一値のオプションを取得する処理
            //-------------------------------------------------------------------------------
            internal string? Get(string name) => Values.TryGetValue(name, out var values) ? values[0] : null;

            //-------------------------------------------------------------------------------
            // 複数指定できるオプションの全値を取得する処理
            //-------------------------------------------------------------------------------
            internal IEnumerable<string> All(string name) => Values.TryGetValue(name, out var values) ? values : [];
        }

        private sealed class UsageException : Exception
        {
            //-------------------------------------------------------------------------------
            // 引数エラーを通常の処理失敗と区別する処理
            //-------------------------------------------------------------------------------
            internal UsageException(string message) : base(message) { }
        }
    }
}
