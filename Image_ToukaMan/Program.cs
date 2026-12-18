namespace Image_ToukaMan
{
    internal static class Program
    {
        //-------------------------------------------------------------------------------
        // 起動引数に応じてGUI表示またはコマンドライン処理を実行する処理
        //-------------------------------------------------------------------------------
        [STAThread]
        static int Main(string[] args)
        {
            var initialFilePath = args.Length == 1 && File.Exists(args[0]) && ImageProcessor.IsSupportedImageFile(args[0])
                ? Path.GetFullPath(args[0]) : null;
            if (args.Length > 0 && initialFilePath is null) return CommandLineRunner.Run(args);
            ApplicationConfiguration.Initialize();
            Application.Run(new Form1(initialFilePath));
            return 0;
        }
    }
}
