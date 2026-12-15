using UnityEngine;

// 外部アセット無しで動くよう、スプライトは全て実行時に生成する（グレースケールで作り、色は SpriteRenderer で着色）。
public static class SpriteFactory
{
    public static Sprite Block, Armor, Glow, Disc, Triangle, White;

    public static void Init()
    {
        if (Block != null) return;
        Block = MakeBlock(false);
        Armor = MakeBlock(true);
        Glow = MakeGlow();
        Disc = MakeDisc();
        Triangle = MakeTriangle();
        White = MakeWhite();
    }

    static Sprite ToSprite(Texture2D t, float ppu)
    {
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), ppu, 0, SpriteMeshType.FullRect);
    }

    static Texture2D NewTex(int w, int h, FilterMode f = FilterMode.Bilinear)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = f, wrapMode = TextureWrapMode.Clamp };
        return t;
    }

    static float RoundRectSdf(float px, float py, float half, float r)
    {
        float qx = Mathf.Abs(px) - (half - r), qy = Mathf.Abs(py) - (half - r);
        float ox = Mathf.Max(qx, 0), oy = Mathf.Max(qy, 0);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
    }

    static Sprite MakeBlock(bool armored)
    {
        const int S = 32;
        var t = NewTex(S, S);
        float half = S * 0.5f - 1.2f;
        for (int y = 0; y < S; y++)
        for (int x = 0; x < S; x++)
        {
            float px = x + 0.5f - S * 0.5f, py = y + 0.5f - S * 0.5f;
            float d = RoundRectSdf(px, py, half, 5f);
            float a = Mathf.Clamp01(0.5f - d);
            float inner = -d;
            // 左上が明るいグラデーション
            float grad = Mathf.Clamp01(((py - px) / (2f * half)) * 0.5f + 0.5f);
            float v;
            if (inner < 2.2f) v = 0.55f;                         // 外周リム
            else if (armored && inner > 4.5f && inner < 7f) v = 1f; // 装甲の内枠
            else v = (armored ? 0.62f : 0.74f) + 0.26f * grad;
            // 左上のハイライト
            if (!armored && px < -3 && py > 3 && inner > 2.2f && inner < 5f) v = 1f;
            t.SetPixel(x, y, new Color(v, v, v, a));
        }
        return ToSprite(t, S);
    }

    static Sprite MakeGlow()
    {
        const int S = 64;
        var t = NewTex(S, S);
        for (int y = 0; y < S; y++)
        for (int x = 0; x < S; x++)
        {
            float dx = (x + 0.5f) / S * 2 - 1, dy = (y + 0.5f) / S * 2 - 1;
            float r = Mathf.Sqrt(dx * dx + dy * dy);
            float a = Mathf.Clamp01(1 - r);
            a = a * a;
            t.SetPixel(x, y, new Color(1, 1, 1, a));
        }
        return ToSprite(t, S);
    }

    static Sprite MakeDisc()
    {
        const int S = 32;
        var t = NewTex(S, S);
        for (int y = 0; y < S; y++)
        for (int x = 0; x < S; x++)
        {
            float px = x + 0.5f - S * 0.5f, py = y + 0.5f - S * 0.5f;
            float r = Mathf.Sqrt(px * px + py * py);
            float a = Mathf.Clamp01(S * 0.5f - 1 - r);
            float v = Mathf.Lerp(1f, 0.7f, r / (S * 0.5f));
            t.SetPixel(x, y, new Color(v, v, v, a));
        }
        return ToSprite(t, S);
    }

    static Sprite MakeTriangle()
    {
        const int S = 32;
        var t = NewTex(S, S);
        for (int y = 0; y < S; y++)
        for (int x = 0; x < S; x++)
        {
            float px = (x + 0.5f) / S, py = (y + 0.5f) / S;
            // 上向きの三角形
            float halfW = (1 - py) * 0.5f;
            float edge = Mathf.Min(halfW - Mathf.Abs(px - 0.5f), py - 0.05f) * S;
            t.SetPixel(x, y, new Color(1, 1, 1, Mathf.Clamp01(edge)));
        }
        return ToSprite(t, S);
    }

    static Sprite MakeWhite()
    {
        var t = NewTex(4, 4, FilterMode.Point);
        for (int y = 0; y < 4; y++)
        for (int x = 0; x < 4; x++) t.SetPixel(x, y, Color.white);
        return ToSprite(t, 4);
    }

    // 盤面の背景（セルのマス目と中央の十字＝床ライン）
    public static Sprite MakeField(int n, int center)
    {
        const int C = 8;
        var t = NewTex(n * C, n * C, FilterMode.Point);
        for (int y = 0; y < n * C; y++)
        for (int x = 0; x < n * C; x++)
        {
            int cx = x / C, cy = y / C;
            bool line = x % C == 0 || y % C == 0;
            Color c = (cx == center || cy == center) ? Color.Lerp(Palette.Field, Palette.FloorLine, 0.45f) : Palette.Field;
            if (line) c = Palette.GridLine;
            t.SetPixel(x, y, c);
        }
        return ToSprite(t, C);
    }
}
