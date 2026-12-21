namespace WinLaunch.Core.Imaging;

public static class BackgroundBlur
{
    // Three separable box passes approximate a Gaussian blur in linear time.
    // Pixels are premultiplied BGRA; treating all channels alike preserves alpha.
    public static void Apply(byte[] pixels, int width, int height, int radius)
    {
        if (width <= 0 || height <= 0 || pixels.Length != checked(width * height * 4))
            throw new ArgumentException("Invalid BGRA image dimensions.");
        radius = Math.Clamp(radius, 0, 64);
        if (radius == 0) return;
        var scratch = new byte[pixels.Length];
        var divisor = radius * 2 + 1;
        for (var pass = 0; pass < 3; pass++)
        {
            for (var y = 0; y < height; y++)
            for (var channel = 0; channel < 4; channel++)
            {
                var row = y * width * 4 + channel;
                var sum = pixels[row] * (radius + 1);
                for (var i = 1; i <= radius; i++) sum += pixels[row + Math.Min(width - 1, i) * 4];
                for (var x = 0; x < width; x++)
                {
                    scratch[row + x * 4] = (byte)(sum / divisor);
                    sum += pixels[row + Math.Min(width - 1, x + radius + 1) * 4] - pixels[row + Math.Max(0, x - radius) * 4];
                }
            }
            for (var x = 0; x < width; x++)
            for (var channel = 0; channel < 4; channel++)
            {
                var column = x * 4 + channel;
                var sum = scratch[column] * (radius + 1);
                for (var i = 1; i <= radius; i++) sum += scratch[column + Math.Min(height - 1, i) * width * 4];
                for (var y = 0; y < height; y++)
                {
                    pixels[column + y * width * 4] = (byte)(sum / divisor);
                    sum += scratch[column + Math.Min(height - 1, y + radius + 1) * width * 4] - scratch[column + Math.Max(0, y - radius) * width * 4];
                }
            }
        }
    }
}
