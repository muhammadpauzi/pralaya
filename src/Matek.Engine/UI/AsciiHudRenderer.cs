using System.Text;
using Matek.Core.Simulation;
using Matek.Core.UI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/// <summary>
/// HUD taktis ASCII tanpa alokasi GC per-frame, digambar memakai 1 SpriteFont monospace.
/// </summary>
public sealed class AsciiHudRenderer
{
    private readonly StringBuilder _hudBuffer = new(256);

    public void Draw(SpriteBatch spriteBatch, SpriteFont? terminalFont, SimulationWorld simulationWorld)
    {
        if ( terminalFont is null )
        {
            return;
        }

        // Pakai ulang _hudBuffer yang sudah dialokasikan di awal agar bebas GC
        _hudBuffer.Clear();
        TerminalLayout.AppendTopBorder(_hudBuffer, 32);
        _hudBuffer.AppendLine();

        _hudBuffer.Append("║ HP  ");
        TerminalLayout.AppendProgressBar(_hudBuffer, simulationWorld.Player.HealthRatio, 12);
        _hudBuffer.Append("             ║");
        _hudBuffer.AppendLine();

        _hudBuffer.Append("║ BOT ");
        _hudBuffer.Append(simulationWorld.CompanionAi.CurrentState.ToString().PadRight(14));
        _hudBuffer.Append("             ║");
        _hudBuffer.AppendLine();

        TerminalLayout.AppendBottomBorder(_hudBuffer, 32);

        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend);
        spriteBatch.DrawString(terminalFont, _hudBuffer, new Vector2(18f, 18f), new Color(135, 240, 185));
        spriteBatch.End();
    }
}
