using UnityEngine;

namespace Codigo4.UI
{
    /// <summary>
    /// Logo propio de la marca ficticia de cámaras (un escudo con borde dorado y fondo azul), dibujado por cálculo en una textura:
    /// no hay archivos de imagen ni se imita a ningún fabricante real. El «4» se pone encima con un texto.
    /// </summary>
    public static class BrandLogo
    {
        public const int Size = 160;

        private static readonly Color Gold = new Color(0.98f, 0.76f, 0.18f, 1f);
        private static readonly Color Navy = new Color(0.04f, 0.08f, 0.17f, 1f);

        private static Sprite _sprite;

        public static Sprite Sprite => _sprite != null ? _sprite : _sprite = Create();

        /// <summary>
        /// ¿Está el punto dentro del escudo? Coordenadas de −1 a 1 (v hacia arriba); <paramref name="scale"/> encoge el contorno.
        /// Lados rectos arriba y punta redondeada abajo.
        /// </summary>
        public static bool Inside(float u, float v, float scale = 1f)
        {
            u /= scale;
            v /= scale;
            if (v > 0.92f || v < -0.98f) return false;
            const float shoulder = -0.05f;
            var halfWidth = 0.80f;
            if (v < shoulder)
            {
                var t = Mathf.Clamp01((shoulder - v) / (1f + shoulder + 0.02f));
                halfWidth *= 1f - Mathf.Pow(t, 1.7f);
            }
            return Mathf.Abs(u) <= halfWidth;
        }

        private static Sprite Create()
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false)
            {
                name = "LogoMarca",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color[Size * Size];
            const int samples = 3;
            for (var y = 0; y < Size; y++)
            {
                for (var x = 0; x < Size; x++)
                {
                    float outer = 0f, inner = 0f;
                    for (var sy = 0; sy < samples; sy++)
                    {
                        for (var sx = 0; sx < samples; sx++)
                        {
                            var u = ((x + (sx + 0.5f) / samples) / Size) * 2f - 1f;
                            var v = ((y + (sy + 0.5f) / samples) / Size) * 2f - 1f;
                            if (Inside(u, v)) outer++;
                            if (Inside(u, v, 0.78f)) inner++;
                        }
                    }
                    var total = samples * samples;
                    var shield = outer / total;
                    var core = inner / total;
                    var color = Color.Lerp(Gold, Navy, core);
                    color.a = shield;
                    pixels[y * Size + x] = color;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, true);
            return Sprite.Create(texture, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
