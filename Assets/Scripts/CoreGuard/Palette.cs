using UnityEngine;

// アートバイブル: 「深い夜空のネイビー × ネオンのミノ × 燃える隕石」
// 背景は暗く彩度低め、ミノは明るいネオン 7 色、危険はオレンジ〜赤、UI は白と金。
public static class Palette
{
    public static readonly Color Bg        = Hex("0B1026");
    public static readonly Color Field     = Hex("111938");
    public static readonly Color GridLine  = Hex("1B2650");
    public static readonly Color FloorLine = Hex("2A3C7A");
    public static readonly Color Border    = Hex("3A4E96");
    public static readonly Color Accent    = Hex("4DD9FF");
    public static readonly Color Warn      = Hex("FF3355");
    public static readonly Color Meteor    = Hex("FF7A3D");
    public static readonly Color MeteorHot = Hex("FFD27A");
    public static readonly Color Core      = Hex("7FF6FF");
    public static readonly Color Text      = Hex("E8EEFF");
    public static readonly Color TextDim   = Hex("8FA3D9");
    public static readonly Color Gold      = Hex("FFD84D");
    public static readonly Color Base      = Hex("8A96B8"); // 基準の床リング

    // I, O, T, S, Z, J, L
    public static readonly Color[] Mino =
    {
        Hex("4DD9FF"), Hex("FFD84D"), Hex("B57BFF"), Hex("6BFF8E"),
        Hex("FF5C7A"), Hex("5C8BFF"), Hex("FFA94D"),
    };

    static Color Hex(string h)
    {
        ColorUtility.TryParseHtmlString("#" + h, out var c);
        return c;
    }
}
