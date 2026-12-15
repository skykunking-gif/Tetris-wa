using UnityEngine;

// 難易度ごとのパラメータ。NORMAL が従来のバランス。
// レベル L における値:
//   落下間隔   = max(FallMin, FallBase * FallDecay^(L-1))
//   隕石間隔   = max(MeteorIntervalMin, MeteorIntervalBase * MeteorIntervalDecay^(L-1))
//   隕石速度   = min(MeteorSpeedMax, MeteorSpeedBase + MeteorSpeedPerLevel * (L-1))
//   大隕石確率 = L < BigFromLevel ? 0 : min(BigMax, BigPerLevel * (L - BigFromLevel + 1))
public class Difficulty
{
    public string Name, Label, Desc;
    public Color Color;
    public int StartCoreHp, MaxCoreHp, FloorHp;
    public float FallBase, FallDecay, FallMin;
    public float MeteorIntervalBase, MeteorIntervalDecay, MeteorIntervalMin;
    public float MeteorSpeedBase, MeteorSpeedPerLevel, MeteorSpeedMax;
    public int BigFromLevel;
    public float BigPerLevel, BigMax;
    public float LevelSeconds, FirstMeteorDelay, ScoreMult;

    public string BestKey => "CoreGuard_Best_" + Name;

    public static readonly Difficulty[] All =
    {
        new()
        {
            Name = "EASY", Label = "やさしい", Color = new Color(0.42f, 1f, 0.56f),
            Desc = "コア HP 5 ／ 床リング 硬め\n隕石は少なく遅い\n大隕石は LV5 から",
            StartCoreHp = 5, MaxCoreHp = 6, FloorHp = 4,
            FallBase = 1.2f, FallDecay = 0.93f, FallMin = 0.45f,
            MeteorIntervalBase = 4.2f, MeteorIntervalDecay = 0.9f, MeteorIntervalMin = 1.0f,
            MeteorSpeedBase = 3.4f, MeteorSpeedPerLevel = 0.3f, MeteorSpeedMax = 7f,
            BigFromLevel = 5, BigPerLevel = 0.05f, BigMax = 0.2f,
            LevelSeconds = 40f, FirstMeteorDelay = 6f, ScoreMult = 1f,
        },
        new()
        {
            Name = "NORMAL", Label = "ふつう", Color = new Color(0.30f, 0.85f, 1f),
            Desc = "コア HP 3\n標準のバランス\n大隕石は LV3 から",
            StartCoreHp = 3, MaxCoreHp = 5, FloorHp = 3,
            FallBase = 1.0f, FallDecay = 0.9f, FallMin = 0.3f,
            MeteorIntervalBase = 3.0f, MeteorIntervalDecay = 0.86f, MeteorIntervalMin = 0.5f,
            MeteorSpeedBase = 4.2f, MeteorSpeedPerLevel = 0.45f, MeteorSpeedMax = 10f,
            BigFromLevel = 3, BigPerLevel = 0.07f, BigMax = 0.35f,
            LevelSeconds = 30f, FirstMeteorDelay = 4f, ScoreMult = 1.5f,
        },
        new()
        {
            Name = "HARD", Label = "むずかしい", Color = new Color(1f, 0.66f, 0.30f),
            Desc = "コア HP 2 ／ 最大 4\n隕石が多く速い\n大隕石は LV2 から",
            StartCoreHp = 2, MaxCoreHp = 4, FloorHp = 3,
            FallBase = 0.85f, FallDecay = 0.88f, FallMin = 0.22f,
            MeteorIntervalBase = 2.2f, MeteorIntervalDecay = 0.84f, MeteorIntervalMin = 0.38f,
            MeteorSpeedBase = 5.2f, MeteorSpeedPerLevel = 0.55f, MeteorSpeedMax = 12f,
            BigFromLevel = 2, BigPerLevel = 0.09f, BigMax = 0.45f,
            LevelSeconds = 25f, FirstMeteorDelay = 2.5f, ScoreMult = 2f,
        },
        new()
        {
            Name = "INSANE", Label = "げきむず", Color = new Color(1f, 0.25f, 0.40f),
            Desc = "コア HP 1 ／ 最大 3\n床リングも脆い\n最初から大隕石が降る",
            StartCoreHp = 1, MaxCoreHp = 3, FloorHp = 2,
            FallBase = 0.7f, FallDecay = 0.87f, FallMin = 0.18f,
            MeteorIntervalBase = 1.6f, MeteorIntervalDecay = 0.85f, MeteorIntervalMin = 0.3f,
            MeteorSpeedBase = 6.5f, MeteorSpeedPerLevel = 0.6f, MeteorSpeedMax = 13f,
            BigFromLevel = 1, BigPerLevel = 0.1f, BigMax = 0.5f,
            LevelSeconds = 20f, FirstMeteorDelay = 2f, ScoreMult = 3f,
        },
    };
}
