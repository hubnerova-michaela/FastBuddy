namespace FastBuddy.App.Controls;

/// <summary>Kruhový ukazatel průběhu půstu kreslený přes Microsoft.Maui.Graphics.</summary>
public sealed class ProgressRing : GraphicsView, IDrawable
{
	public static readonly BindableProperty ProgressProperty = BindableProperty.Create(
		nameof(Progress), typeof(double), typeof(ProgressRing), 0d, propertyChanged: Redraw);

	public static readonly BindableProperty TrackColorProperty = BindableProperty.Create(
		nameof(TrackColor), typeof(Color), typeof(ProgressRing), Colors.LightGray, propertyChanged: Redraw);

	public static readonly BindableProperty RingColorProperty = BindableProperty.Create(
		nameof(RingColor), typeof(Color), typeof(ProgressRing), Colors.SeaGreen, propertyChanged: Redraw);

	public static readonly BindableProperty OverflowColorProperty = BindableProperty.Create(
		nameof(OverflowColor), typeof(Color), typeof(ProgressRing), Colors.Orange, propertyChanged: Redraw);

	public static readonly BindableProperty ThicknessProperty = BindableProperty.Create(
		nameof(Thickness), typeof(float), typeof(ProgressRing), 18f, propertyChanged: Redraw);

	public ProgressRing() => Drawable = this;

	public double Progress { get => (double)GetValue(ProgressProperty); set => SetValue(ProgressProperty, value); }
	public Color TrackColor { get => (Color)GetValue(TrackColorProperty); set => SetValue(TrackColorProperty, value); }
	public Color RingColor { get => (Color)GetValue(RingColorProperty); set => SetValue(RingColorProperty, value); }
	public Color OverflowColor { get => (Color)GetValue(OverflowColorProperty); set => SetValue(OverflowColorProperty, value); }
	public float Thickness { get => (float)GetValue(ThicknessProperty); set => SetValue(ThicknessProperty, value); }

	private static void Redraw(BindableObject b, object o, object n) => ((ProgressRing)b).Invalidate();

	public void Draw(ICanvas canvas, RectF rect)
	{
		var size = Math.Min(rect.Width, rect.Height) - Thickness;
		if (size <= 0) return;
		var x = rect.Center.X - size / 2;
		var y = rect.Center.Y - size / 2;

		canvas.StrokeLineCap = LineCap.Round;
		canvas.StrokeSize = Thickness;

		canvas.StrokeColor = TrackColor;
		canvas.DrawCircle(rect.Center.X, rect.Center.Y, size / 2);

		var p = Math.Max(0, Progress);
		DrawArc(canvas, x, y, size, Math.Min(p, 1), RingColor);
		if (p > 1)
			DrawArc(canvas, x, y, size, Math.Min(p - 1, 1), OverflowColor);
	}

	private static void DrawArc(ICanvas canvas, float x, float y, float size, double fraction, Color color)
	{
		if (fraction <= 0) return;
		canvas.StrokeColor = color;
		if (fraction >= 0.999)
		{
			canvas.DrawCircle(x + size / 2, y + size / 2, size / 2);
			return;
		}
		// 0° = 3 hodiny, kladné úhly proti směru hodinových ručiček → začínáme nahoře (90°) a jdeme po směru.
		var end = 90f - (float)(fraction * 360);
		canvas.DrawArc(x, y, size, size, 90f, end, clockwise: true, closed: false);
	}
}
