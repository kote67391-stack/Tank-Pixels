using UnityEngine;

public class PixelSkin : MonoBehaviour
{
    public enum Kind { Hull, Turret, Tracks, Wheel, Star }

    public Kind kind;
    public Vector2 tiling = Vector2.one;

    // пиксельная звезда 16x16, сверху вниз (R - красный пиксель)
    static readonly string[] StarRows =
    {
        "................",
        ".......RR.......",
        ".......RR.......",
        "......RRRR......",
        "......RRRR......",
        ".RRRRRRRRRRRRRR.",
        "..RRRRRRRRRRRR..",
        "...RRRRRRRRRR...",
        "....RRRRRRRR....",
        "....RRRRRRRR....",
        "...RRRR..RRRR...",
        "...RRR....RRR...",
        "..RRR......RRR..",
        "..RR........RR..",
        "................",
        "................"
    };

    void Awake()
    {
        var tex = new Texture2D(16, 16, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;   // чёткие пиксели без размытия
        tex.wrapMode = TextureWrapMode.Repeat;

        var rnd = new System.Random((int)kind * 17 + 3);
        Color baseCol, darkCol;
        switch (kind)
        {
            case Kind.Turret:
            case Kind.Star:
                baseCol = new Color(0.42f, 0.52f, 0.27f);
                darkCol = new Color(0.34f, 0.43f, 0.21f);
                break;
            case Kind.Tracks:
                baseCol = new Color(0.14f, 0.14f, 0.15f);
                darkCol = new Color(0.10f, 0.10f, 0.11f);
                break;
            case Kind.Wheel:
                baseCol = new Color(0.30f, 0.36f, 0.20f);
                darkCol = new Color(0.24f, 0.29f, 0.16f);
                break;
            default:
                baseCol = new Color(0.33f, 0.42f, 0.2f);
                darkCol = new Color(0.25f, 0.33f, 0.15f);
                break;
        }

        for (int y = 0; y < 16; y++)
        {
            for (int x = 0; x < 16; x++)
            {
                Color c = rnd.NextDouble() < 0.25 ? darkCol : baseCol;

                if (kind == Kind.Tracks && (x % 4 == 0 || y % 4 == 0))
                    c = new Color(0.38f, 0.38f, 0.4f);   // звенья гусеницы

                if (kind == Kind.Wheel)
                {
                    bool rim = x == 0 || y == 0 || x == 15 || y == 15;
                    bool hub = x >= 6 && x <= 9 && y >= 6 && y <= 9;
                    if (rim) c = new Color(0.72f, 0.74f, 0.66f);   // светлый обод
                    else if (hub) c = new Color(0.12f, 0.13f, 0.10f); // тёмная ступица
                }

                if (kind == Kind.Star && StarRows[15 - y][x] == 'R')
                    c = new Color(0.85f, 0.1f, 0.15f);

                tex.SetPixel(x, y, c);
            }
        }
        tex.Apply();

        var r = GetComponent<Renderer>();
        r.material.mainTexture = tex;
        r.material.mainTextureScale = tiling;
    }
}