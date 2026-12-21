namespace WinHud.Experiments.Assistant.Tests;

public class PathsTests
{
    [Fact]
    public void The_default_model_lives_in_the_local_models_folder()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        Assert.Equal(Path.Combine(local, "WinHUD", "models", "gemma-4-12b-it-qat-q4_0.gguf"), Paths.DefaultModel);
        Assert.Equal(Path.Combine(local, "WinHUD", "cuda"), Paths.Cuda);
        Assert.Equal(Path.Combine(local, "WinHUD", "experiment-korean.txt"), Paths.KoreanAnswers);
    }

    [Fact]
    public void Keys_live_in_roaming_app_data()
    {
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        Assert.Equal(Path.Combine(roaming, "WinHUD", "experiment-keys.dat"), Paths.Keys);
    }

    [Fact]
    public void The_official_model_hash_is_lowercase_hex()
    {
        Assert.Equal(64, Paths.ModelSha256.Length);
        Assert.Matches("^[0-9a-f]+$", Paths.ModelSha256);
    }
}
