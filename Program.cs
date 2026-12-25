// this will be a drawing stabilizer using vector math and a velocity-adative low pass filter to reduce any jitter

// also, this is my first video... I hope you enjoy :)

// I have recorded this video 3 times now so bear with me if things arent good lol...

using System;

var stabilizer = new AdaptiveStabilizer(1.5);
stabilizer.Reset(new Point2D(0, 0), 0);

for (int i = 0; i <= 20; i++)
{
	var raw = new Point2D(i * 3, i % 2 == 0 ? 2 : -2);
	var smooth = stabilizer.Update(raw, i / 60.0);

	Console.WriteLine($"Raw: {raw.Y:F2} | Filtered: {smooth.Y:F2}");
}

public readonly record struct Point2D(double X, double Y)
{
	public double Magnitude => Math.Sqrt(X * X + Y * Y);

	public static Point2D operator +(Point2D a, Point2D b)
		=> new (a.X + b.X, a.Y + b.Y);

	public static Point2D operator -(Point2D a, Point2D b)
		=> new(a.X - b.X, a.Y - b.Y);

	public static Point2D operator *(Point2D point, double scale)
		=> new (point.X * scale, point.Y * scale);

	public static Point2D operator /(Point2D point, double divisor)
		=> new(point.X / divisor, point.Y / divisor);

	// now we lerp it for real this time ;)
	public static Point2D Lerp(Point2D from, Point2D to, double alpha)
	{
		return from + (to - from) * alpha;
	}
}




public sealed class AdaptiveStabilizer{
	private readonly double _minCutoff;
	private Point2D _smoothedPos;
	private double _previousTime;

	public AdaptiveStabilizer(double minCutoff)
	{
		if (minCutoff <= 0 || !double.IsFinite(minCutoff))
			throw new ArgumentOutOfRangeException(nameof(minCutoff));

		_minCutoff = minCutoff;
	}

	public void Reset(Point2D pos, double time)
	{
		_smoothedPos = pos;
		_previousTime = time;
	}

	public Point2D Update(Point2D raw, double time)
	{
		double deltaTime = time - _previousTime;

		if (deltaTime <= 0)
			return _smoothedPos;

		double alpha = CalculateAlpha(_minCutoff, deltaTime);

		_smoothedPos = Point2D.Lerp(_smoothedPos, raw, alpha);
		_previousTime = time;

		return _smoothedPos;
	}

	private static double CalculateAlpha(double x, double deltaTime)
	{
		double output = 1.0 / (2.0 * Math.PI * x);
		return deltaTime / (deltaTime + output);
	}
}
