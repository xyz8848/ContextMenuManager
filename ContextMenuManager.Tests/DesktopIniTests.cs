using ContextMenuManager.Methods;
using System;
using System.IO;
using Xunit;

namespace ContextMenuManager.Tests
{
    [Collection("Sequential")]
    public sealed class DesktopIniTests : IDisposable
    {
        private readonly string tempDir = Path.Combine(
            Path.GetTempPath(), "cmm-tests-desktopini", Guid.NewGuid().ToString("N"));

        public DesktopIniTests()
        {
            Directory.CreateDirectory(tempDir);
        }

        public void Dispose()
        {
            try { Directory.Delete(tempDir, true); } catch { }
        }

        [Fact]
        public void Set_Get_Delete_LocalizedFileNames()
        {
            string file = Path.Combine(tempDir, "demo.lnk");
            File.WriteAllText(file, "x");
            Assert.Equal(Path.Combine(tempDir, "desktop.ini"), DesktopIni.GetDesktopIniPath(file));

            Assert.Equal(string.Empty, DesktopIni.GetLocalizedFileNames(file));

            DesktopIni.SetLocalizedFileNames(file, "My Localized Name");
            Assert.Equal("My Localized Name", DesktopIni.GetLocalizedFileNames(file));
            Assert.Equal("My Localized Name", DesktopIni.GetLocalizedFileNames(file, true));
            Assert.Contains("[LocalizedFileNames]", File.ReadAllText(DesktopIni.GetDesktopIniPath(file)));

            DesktopIni.DeleteLocalizedFileNames(file);
            Assert.Equal(string.Empty, DesktopIni.GetLocalizedFileNames(file));
        }
    }
}
