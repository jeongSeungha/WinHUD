using WinHud.Experiments.Assistant.Probes;

namespace WinHud.Experiments.Assistant.Tests;

public class PreflightTests
{
    [Fact]
    public void The_driver_version_is_read_from_nvidia_smi_output()
    {
        Assert.Equal(new Version(566, 36), DriverVersion.Parse("566.36\r\n"));
        Assert.Null(DriverVersion.Parse(""));
        Assert.True(DriverVersion.Parse("566.36")! >= PreflightCommand.MinimumDriver);
        Assert.False(DriverVersion.Parse("546.01")! >= PreflightCommand.MinimumDriver);
    }

    [Fact]
    public void Cuda_files_come_from_the_folder_or_the_toolkit()
    {
        var folder = Directory.CreateTempSubdirectory("winhud-cuda-").FullName;
        var toolkit = Directory.CreateTempSubdirectory("winhud-toolkit-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, "cudart64_12.dll"), "");
            Assert.Equal(new[] { "cublas64_12.dll", "cublasLt64_12.dll" }, CudaFiles.Missing(folder));
            Assert.Equal("missing", CudaFiles.Source(folder, toolkit));

            foreach (var file in CudaFiles.Required)
            {
                File.WriteAllText(Path.Combine(toolkit, file), "");
            }

            Assert.Equal("toolkit", CudaFiles.Source(folder, toolkit));

            foreach (var file in CudaFiles.Required)
            {
                File.WriteAllText(Path.Combine(folder, file), "");
            }

            Assert.Equal("folder", CudaFiles.Source(folder, null));
        }
        finally
        {
            Directory.Delete(folder, true);
            Directory.Delete(toolkit, true);
        }
    }
}
