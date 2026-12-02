namespace Matek.Core.UI;

/// <summary>
/// State timer dan transparansi fade-in/hold/fade-out deterministik untuk pre-screen logo.
/// </summary>
public sealed class SplashScreenState
{
    public float FadeInSeconds { get; }
    public float HoldSeconds { get; }
    public float FadeOutSeconds { get; }

    public float ElapsedSeconds { get; private set; }
    public float Alpha { get; private set; }
    public bool IsFinished { get; private set; }

    public float TotalDurationSeconds => FadeInSeconds + HoldSeconds + FadeOutSeconds;

    public SplashScreenState(
        float fadeInSeconds = 0.6f,
        float holdSeconds = 1.4f,
        float fadeOutSeconds = 0.6f)
    {
        FadeInSeconds = MathF.Max(0f, fadeInSeconds);
        HoldSeconds = MathF.Max(0f, holdSeconds);
        FadeOutSeconds = MathF.Max(0f, fadeOutSeconds);
    }

    public void Update(float elapsedSeconds)
    {
        if ( IsFinished || elapsedSeconds <= 0f )
        {
            return;
        }

        ElapsedSeconds += elapsedSeconds;

        if ( ElapsedSeconds < FadeInSeconds )
        {
            Alpha = FadeInSeconds > 0f ? Math.Clamp(ElapsedSeconds / FadeInSeconds, 0f, 1f) : 1f;
        }
        else if ( ElapsedSeconds < FadeInSeconds + HoldSeconds )
        {
            Alpha = 1f;
        }
        else if ( ElapsedSeconds < TotalDurationSeconds )
        {
            float fadeOutElapsed = ElapsedSeconds - ( FadeInSeconds + HoldSeconds );
            Alpha = FadeOutSeconds > 0f ? Math.Clamp(1f - ( fadeOutElapsed / FadeOutSeconds ), 0f, 1f) : 0f;
        }
        else
        {
            Alpha = 0f;
            IsFinished = true;
        }
    }

    public void Skip()
    {
        ElapsedSeconds = TotalDurationSeconds;
        Alpha = 0f;
        IsFinished = true;
    }
}
