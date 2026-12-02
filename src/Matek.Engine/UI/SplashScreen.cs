using Matek.Core.UI;
using Matek.Engine.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace Matek.Engine.UI;

/// <summary>
/// Pre-screen logo minimalis: latar hitam murni dengan logo tipografi putih murni di tengah layar.
/// </summary>
public sealed class SplashScreen
{
    public SplashScreenState State { get; } = new(fadeInSeconds: 0.6f, holdSeconds: 2.0f, fadeOutSeconds: 0.6f);
    public string LogoText { get; set; } = "MATEK";
    public float LogoScale { get; set; } = 1.0f;

    public bool Update(float elapsedSeconds, InputRouter inputRouter)
    {
        if ( inputRouter.IsMenuConfirmPressed() ||
            inputRouter.IsPauseTogglePressed() ||
            inputRouter.IsLeftClickJustPressed )
        {
            State.Skip();
        }
        else
        {
            State.Update(elapsedSeconds);
        }

        return State.IsFinished;
    }

    public void Draw(GraphicsDevice graphicsDevice, SpriteBatch spriteBatch, SpriteFont? logoFont, Viewport viewport)
    {
        graphicsDevice.Clear(Color.Black);

        if ( logoFont is null || State.Alpha <= 0.001f )
        {
            return;
        }

        Vector2 logoSize = logoFont.MeasureString(LogoText) * LogoScale;
        Vector2 logoPosition = new(
            ( viewport.Width - logoSize.X ) * 0.5f,
            ( viewport.Height - logoSize.Y ) * 0.5f
        );

        // SamplerState.LinearClamp menjaga tepi huruf tetap halus saat dirender di ukuran 64pt
        spriteBatch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp, null, null);
        spriteBatch.DrawString(
            logoFont,
            LogoText,
            logoPosition,
            Color.White * State.Alpha,
            0f,
            Vector2.Zero,
            LogoScale,
            SpriteEffects.None,
            0f
        );
        spriteBatch.End();
    }
}
