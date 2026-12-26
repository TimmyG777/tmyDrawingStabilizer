// this will be a drawing stabilizer using vector math and a velocity-adative low pass filter to reduce any jitter

// also, this is my first video... I hope you enjoy :)

// I have recorded this video 3 times now so bear with me if things arent good lol...


public readonly record struct Point2D(double X, double Y)
{
    public double Magnitude => Math.Sqrt(X * X + Y * Y);

    public static Point2D operator +(Point2D a, Point2D b)
        => new(a.X + b.X, a.Y + b.Y);

    public static Point2D operator -(Point2D a, Point2D b)
        => new(a.X - b.X, a.Y - b.Y);

    public static Point2D operator *(Point2D point, double scale)
        => new(point.X * scale, point.Y * scale);

    public static Point2D operator /(Point2D point, double divisor)
        => new(point.X / divisor, point.Y / divisor);

    // now we lerp it for real this time ;)
    public static Point2D Lerp(Point2D from, Point2D to, double alpha)
    {
        return from + (to - from) * alpha;
    }
}




// This is part 2 of the series.
// This time I will be using VS Code instead of LazyVim.

// I am still new Neovim, so all of the keymaps are not muscle memory yet.
// For simplicity, I am going to use VS Code this time :) ENJOY

public sealed class AdaptiveStabilizer
{
    private readonly double _minCutoff;

    private readonly double _beta;
    private readonly double _derivative;

    private Point2D _prevRaw;
    private Point2D _filteredVelocity;
    private bool _init;
    private Point2D _smoothedPos;
    private double _previousTime;

    public AdaptiveStabilizer(double minCutoff, double beta = 0.015, double derivativeCutoff = 1.0)
    {
        if (!double.IsFinite(minCutoff) || minCutoff <= 0)
            throw new ArgumentOutOfRangeException(nameof(minCutoff));

        if (!double.IsFinite(beta) || beta <= 0)
            throw new ArgumentOutOfRangeException(nameof(beta));

        if (!double.IsFinite(derivativeCutoff) || derivativeCutoff <= 0)
            throw new ArgumentOutOfRangeException(nameof(derivativeCutoff));


        _minCutoff = minCutoff;
        _beta = beta;
        _derivative = derivativeCutoff;
    }

    public void Reset(Point2D pos, double time)
    {
        _smoothedPos = pos;
        _previousTime = time;
        _prevRaw = pos;
        _filteredVelocity = default;
        _init = true;
    }

    public Point2D Update(Point2D raw, double time)
    {
        if (!_init)
            throw new InvalidOperationException("Reset the filter first.");

        double deltaTime = time - _previousTime;

        if (!double.IsFinite(deltaTime) || deltaTime < 0)
            throw new ArgumentOutOfRangeException(nameof(deltaTime));

        if (deltaTime == 0) return _smoothedPos;

        Point2D velocity = (raw - _prevRaw) / deltaTime;

        double derivativeAlpha = CalculateAlpha(_derivative, deltaTime);

        _filteredVelocity = Point2D.Lerp(_filteredVelocity, velocity, derivativeAlpha);

        double cutoff = _minCutoff + _beta * _filteredVelocity.Magnitude;

        double alpha = CalculateAlpha(cutoff, deltaTime);

        _smoothedPos = Point2D.Lerp(_smoothedPos, raw, alpha);

        _prevRaw = raw;
        _previousTime = time;

        return _smoothedPos;
    }

    private static double CalculateAlpha(double x, double deltaTime)
    {
        double output = 1.0 / (2.0 * Math.PI * x);
        return deltaTime / (deltaTime + output);
    }
}
