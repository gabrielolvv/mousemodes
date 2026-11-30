using System;
using System.Reflection;
using Xunit;

namespace MouseModes.Tests
{
    /// <summary>A barra de rolagem fina, sem janela: só o estado do arraste.</summary>
    public class ThinScrollBarTests
    {
        private sealed class ProbeBar : ThinScrollBar
        {
            public void StartDragging()
            {
                typeof(ThinScrollBar).GetField("dragging", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(this, true);
            }

            public void LoseCapture()
            {
                OnMouseCaptureChanged(EventArgs.Empty);
            }
        }

        [Fact]
        public void LosingTheMouseCaptureEndsTheDrag()
        {
            // Alt+Tab no meio do arraste: o botão sobe em outra janela, e a barra não pode continuar arrastando.
            using (var bar = new ProbeBar())
            {
                bar.StartDragging();
                Assert.True(bar.Dragging);
                bar.LoseCapture();
                Assert.False(bar.Dragging);
                bar.LoseCapture(); // de novo, sem arraste: nada muda
                Assert.False(bar.Dragging);
            }
        }
    }
}
