namespace backend.Util
{
    /// <summary>
    /// 開發用：從專案往上層目錄尋找 <c>.env</c> 並載入為環境變數。
    /// 已存在的環境變數不會被覆蓋（部署平台設定優先）。<c>.env</c> 不得提交到 git。
    /// </summary>
    public static class EnvFile
    {
        public static void LoadFromParents(string startDirectory, string fileName = ".env")
        {
            var dir = new DirectoryInfo(startDirectory);
            while (dir != null)
            {
                var path = Path.Combine(dir.FullName, fileName);
                if (File.Exists(path))
                {
                    Load(path);
                    return;
                }
                dir = dir.Parent;
            }
        }

        public static void Load(string path)
        {
            foreach (var raw in File.ReadAllLines(path))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith('#')) continue;
                if (line.StartsWith("export ")) line = line[7..].TrimStart();

                var idx = line.IndexOf('=');
                if (idx <= 0) continue;

                var key = line[..idx].Trim();
                var value = line[(idx + 1)..].Trim();
                if (value.Length >= 2 &&
                    ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
                {
                    value = value[1..^1];
                }

                if (Environment.GetEnvironmentVariable(key) == null)
                    Environment.SetEnvironmentVariable(key, value);
            }
        }
    }
}
