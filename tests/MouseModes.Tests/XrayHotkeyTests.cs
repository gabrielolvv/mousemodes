using System.Windows.Forms;
using Xunit;

namespace MouseModes.Tests
{
    /// <summary>
    /// O atalho opcional do Raio-X: como é gravado no config, o conflito com o de trocar de modo e o registro recusado
    /// sem chamar o Windows. Nenhum atalho é registrado de verdade.
    /// </summary>
    public class XrayHotkeyTests
    {
        private static readonly uint Ctrl = HotkeyWindow.ModsFrom(Keys.Control);
        private static readonly uint Alt = HotkeyWindow.ModsFrom(Keys.Alt);
        private static readonly uint Shift = HotkeyWindow.ModsFrom(Keys.Shift);

        [Fact]
        public void StartsWithoutAnyAndSurvivesExportAndImport()
        {
            Assert.Null(AppConfig.CreateDefault().XrayHotkey);
            var here = new AppConfig();
            here.CopySettingsFrom(new AppConfig { XrayHotkey = "Ctrl+Alt+X" }.ForExport());
            Assert.Equal("Ctrl+Alt+X", here.XrayHotkey);
        }

        [Fact]
        public void StoresTheFieldOrNothing()
        {
            var cfg = new AppConfig { Hotkey = 0 }; // trocar de modo: Ctrl+Alt+M
            SettingsForm.StoreXrayHotkey(cfg, Ctrl | Alt, Keys.X);
            Assert.Equal("Ctrl+Alt+X", cfg.XrayHotkey);

            SettingsForm.StoreXrayHotkey(cfg, 0, Keys.None); // botão Nenhum
            Assert.Null(cfg.XrayHotkey);

            SettingsForm.StoreXrayHotkey(cfg, Shift, Keys.X); // sem Ctrl nem Alt: não é atalho
            Assert.Null(cfg.XrayHotkey);

            SettingsForm.StoreXrayHotkey(cfg, Ctrl | Alt, Keys.M); // o mesmo de trocar de modo
            Assert.Null(cfg.XrayHotkey);

            cfg.CustomHotkey = "Ctrl+Shift+K"; // com o de trocar de modo livre, vale contra ele
            SettingsForm.StoreXrayHotkey(cfg, Ctrl | Shift, Keys.K);
            Assert.Null(cfg.XrayHotkey);
            SettingsForm.StoreXrayHotkey(cfg, Ctrl | Alt, Keys.M);
            Assert.Equal("Ctrl+Alt+M", cfg.XrayHotkey);
        }

        [Fact]
        public void ChoosingTheSameForSwitchingModesDropsTheXrayOne()
        {
            // A configuração guiada só mostra o de trocar de modo: se ele vira o do Raio-X, o do Raio-X sai.
            var cfg = new AppConfig { XrayHotkey = "Ctrl+Alt+X" };
            SettingsForm.StoreHotkey(cfg, Ctrl | Alt, Keys.K);
            Assert.Equal("Ctrl+Alt+X", cfg.XrayHotkey);
            SettingsForm.StoreHotkey(cfg, Ctrl | Alt, Keys.X);
            Assert.Equal("Ctrl+Alt+X", cfg.CustomHotkey);
            Assert.Null(cfg.XrayHotkey);
        }

        [Fact]
        public void EachFieldRefusesTheOthersCombination()
        {
            using (var mode = new HotkeyBox())
            using (var xray = new HotkeyBox())
            {
                mode.SetValue(Ctrl | Alt, Keys.M);
                xray.SetValue(0, Keys.None);
                mode.Conflict = (m, k) => SettingsForm.SameAs(xray, m, k, "abrir o Raio-X");
                xray.Conflict = (m, k) => SettingsForm.SameAs(mode, m, k, "trocar de modo");

                Assert.True(xray.HandleKey(Keys.M | Keys.Control | Keys.Alt));
                Assert.Equal(HotkeyBoxState.Problem, xray.State);
                Assert.Contains("trocar de modo", xray.Text);
                Assert.Equal(Keys.None, xray.Key); // continua sem nenhum

                Assert.True(xray.HandleKey(Keys.X | Keys.Control | Keys.Alt));
                Assert.Equal(Keys.X, xray.Key);

                Assert.True(mode.HandleKey(Keys.X | Keys.Control | Keys.Alt));
                Assert.Equal(HotkeyBoxState.Problem, mode.State);
                Assert.Equal(Keys.M, mode.Key);

                // Vazio não conflita com nada.
                xray.SetValue(0, Keys.None);
                Assert.True(mode.HandleKey(Keys.X | Keys.Control | Keys.Alt));
                Assert.Equal(Keys.X, mode.Key);
            }
        }

        [Fact]
        public void InvalidCombinationIsNotRegistered()
        {
            // Recusada antes de chamar o Windows: nada é registrado.
            using (var window = new HotkeyWindow())
            {
                Assert.False(window.RegisterExact(Shift, Keys.X));
                Assert.False(window.RegisterExact(Alt, Keys.F4));
                Assert.Null(window.ActiveCaps);
                window.Unregister(); // sem nada registrado, não faz nada
            }
        }
    }
}
