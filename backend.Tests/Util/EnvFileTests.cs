using backend.Util;

namespace backend.Tests.Util;

public class EnvFileTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("envfile-tests").FullName;
    private readonly List<string> _keys = [];

    private string Key(string suffix)
    {
        var key = $"SRTEST_{Guid.NewGuid():N}_{suffix}";
        _keys.Add(key);
        return key;
    }

    public void Dispose()
    {
        foreach (var k in _keys) Environment.SetEnvironmentVariable(k, null);
        Directory.Delete(_dir, true);
    }

    [Fact]
    public void Plain_quoted_export_and_comment_lines_are_handled()
    {
        string plain = Key("A"), dq = Key("B"), sq = Key("C"), exp = Key("D"), spaced = Key("E");
        var path = Path.Combine(_dir, ".env");
        File.WriteAllText(path, string.Join('\n',
            "# a comment",
            "",
            $"{plain}=value",
            $"{dq}=\"double quoted\"",
            $"{sq}='single quoted'",
            $"export {exp}=exported",
            $"  {spaced}  =  padded  ",
            "this line has no equals sign"));

        EnvFile.Load(path);

        Assert.Equal("value", Environment.GetEnvironmentVariable(plain));
        Assert.Equal("double quoted", Environment.GetEnvironmentVariable(dq));
        Assert.Equal("single quoted", Environment.GetEnvironmentVariable(sq));
        Assert.Equal("exported", Environment.GetEnvironmentVariable(exp));
        Assert.Equal("padded", Environment.GetEnvironmentVariable(spaced));
    }

    [Fact]
    public void Value_may_contain_equals_signs()
    {
        var key = Key("URL");
        var path = Path.Combine(_dir, ".env");
        File.WriteAllText(path, $"{key}=postgresql://u:p@h/db?sslmode=require&x=1");
        EnvFile.Load(path);
        Assert.Equal("postgresql://u:p@h/db?sslmode=require&x=1", Environment.GetEnvironmentVariable(key));
    }

    [Fact]
    public void Existing_environment_variables_are_not_overwritten()
    {
        var key = Key("KEEP");
        Environment.SetEnvironmentVariable(key, "from-platform");
        var path = Path.Combine(_dir, ".env");
        File.WriteAllText(path, $"{key}=from-file");

        EnvFile.Load(path);

        Assert.Equal("from-platform", Environment.GetEnvironmentVariable(key));
    }

    [Fact]
    public void LoadFromParents_finds_the_nearest_env_file_upwards()
    {
        var key = Key("PARENT");
        File.WriteAllText(Path.Combine(_dir, ".env"), $"{key}=found");
        var nested = Directory.CreateDirectory(Path.Combine(_dir, "a", "b")).FullName;

        EnvFile.LoadFromParents(nested);

        Assert.Equal("found", Environment.GetEnvironmentVariable(key));
    }
}
