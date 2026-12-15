using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

// CORE GUARD（リング版）
// ・盤面は「リング × 扇形セクター」の円形グリッド。コアと隕石が来る宇宙の間に、最初から 1 周の「床リング」がある。
// ・ミノはコアから外へ向かって出てきて、床リング（と積んだブロック）にぶつかって止まる → 壁は内側へ積み重なる。
// ・隕石は外から飛んできてブロックを削る。削られた列は外側へ詰まる。列を貫通した隕石はコアに当たる。
// ・リングを 1 周埋めると圧縮されて消え（内側のブロックは外へ詰まる）、床リングの耐久 +1 ＋コア回復。コア HP 0、またはミノを出す場所が無くなるとゲームオーバー。
public class CoreGuardGame : MonoBehaviour
{
    const int S = 26;                     // セクター数（1 周のマス数）
    const int Rings = 9;                  // リング数（0 = コア側, Rings-1 = 床リング）
    const float CoreR = 3f;               // コアの半径（リング 0 の内径）
    const float RingT = 0.9f;             // リングの厚み
    const float OuterR = CoreR + Rings * RingT;
    const float SectorAng = Mathf.PI * 2f / S;
    const int BaseColor = 7;              // 床リングの色 ID
    const int MaxArmorHp = 5;
    const float LockDelay = 0.5f;
    const int MaxLockResets = 12;
    const float Das = 0.16f, Arr = 0.05f;
    const float MeteorSpawnDist = 26f;

    [SerializeField] Material spriteMaterial; // URP の Sprite-Unlit-Default
    [SerializeField] Material meshMaterial;   // CoreGuard/VertexColorUnlit

    enum State { Title, Playing, Paused, GameOver }
    State state = State.Title;

    class Meteor
    {
        public Vector2 pos, vel;
        public bool big, entered;
        public Transform tr;
        public SpriteRenderer marker;
    }

    class Particle
    {
        public SpriteRenderer sr;
        public Vector2 vel;
        public float life, maxLife, size;
    }

    // 盤面 [sector, ring]
    readonly int[,] hp = new int[S, Rings];
    readonly int[,] colorId = new int[S, Rings];
    readonly bool[,] armored = new bool[S, Rings];
    bool boardDirty = true;

    // 操作中のミノ（x = セクター, y = リング。y が大きいほど外側）
    bool pieceActive;
    int curType, nextType;
    Vector2Int[] curShape = new Vector2Int[4];
    Vector2Int curPos;
    float fallTimer, lockTimer;
    int lockResets;
    readonly float[] holdTime = new float[3], repTime = new float[3];
    readonly List<int> bag = new();
    bool mouseAim;
    float aimTimer;

    // 難易度
    int diffIndex = 1;
    Difficulty Diff => Difficulty.All[diffIndex];
    readonly int[] bests = new int[Difficulty.All.Length];

    // 進行
    int score, best, coreHp;
    float playTime, meteorTimer, stateTime;
    int Level => 1 + Mathf.FloorToInt(playTime / Diff.LevelSeconds);
    // 外へ 1 マス進む間隔（秒）。レベルが上がると少しずつ速くなる
    float FallInterval => Mathf.Max(Diff.FallMin, Diff.FallBase * Mathf.Pow(Diff.FallDecay, Level - 1));
    float MeteorInterval => Mathf.Max(Diff.MeteorIntervalMin, Diff.MeteorIntervalBase * Mathf.Pow(Diff.MeteorIntervalDecay, Level - 1));
    float MeteorSpeed => Mathf.Min(Diff.MeteorSpeedMax, Diff.MeteorSpeedBase + Diff.MeteorSpeedPerLevel * (Level - 1));
    float BigChance => Level < Diff.BigFromLevel ? 0f : Mathf.Min(Diff.BigMax, Diff.BigPerLevel * (Level - Diff.BigFromLevel + 1));
    int MaxCoreHp => Diff.MaxCoreHp;

    // 難易度のスコア倍率をかけて加算
    void AddScore(int pts) => score += Mathf.RoundToInt(pts * Diff.ScoreMult);

    // 表示
    Camera cam;
    AudioSource sfx;
    CoreGuardHud hud;
    Material spriteMat, meshMat;
    Transform world;
    RingMesh bgMesh, boardMesh, laneMesh, ghostMesh, pieceMesh, coreRingMesh;
    readonly SpriteRenderer[] nextSr = new SpriteRenderer[4];
    SpriteRenderer nextWindow;
    const float NextWindowR = 1.25f;      // コア中央の NEXT 窓の半径（HP 目盛り CoreR*0.45 より内側）
    const float NextBlock = 0.55f;        // NEXT プレビューの 1 マスの大きさ
    const float NextY = 0.1f;             // NEXT ミノの中心の高さ
    const float NextLabelY = -0.85f;      // 「NEXT」ラベルの高さ
    SpriteRenderer coreBody, coreGlow, coreInner;
    readonly List<SpriteRenderer> stars = new();
    readonly List<float> starPhase = new();
    readonly List<Meteor> meteors = new();
    readonly Particle[] particles = new Particle[360];
    int particleCursor;
    float shake, coreFlash;

    // ------------------------------------------------------------------
    // 座標変換
    static int Wrap(int s) => ((s % S) + S) % S;
    static int ShortDiff(int a, int b) => ((a - b) % S + S + S / 2) % S - S / 2;

    static Vector2 CellCenter(int sector, int ring)
    {
        float a = (sector + 0.5f) * SectorAng;
        float r = CoreR + (ring + 0.5f) * RingT;
        return new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
    }

    static float AngleOf(Vector2 p)
    {
        float a = Mathf.Atan2(p.y, p.x);
        return a < 0 ? a + Mathf.PI * 2f : a;
    }

    static bool ToCell(Vector2 p, out int sector, out int ring)
    {
        ring = Mathf.FloorToInt((p.magnitude - CoreR) / RingT);
        sector = Mathf.Min(S - 1, (int)(AngleOf(p) / SectorAng));
        return ring >= 0 && ring < Rings;
    }

    static Color ColorOf(int id) => id == BaseColor ? Palette.Base : Palette.Mino[id];

    // ------------------------------------------------------------------
    void Awake()
    {
        SpriteFactory.Init();
        SfxBank.Init();
        // ビルドでもシェーダーが含まれるよう、シーン側でマテリアルアセットを割り当てておく。
        spriteMat = spriteMaterial != null ? spriteMaterial
            : new Material(Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default"));
        meshMat = meshMaterial != null ? meshMaterial : new Material(Shader.Find("CoreGuard/VertexColorUnlit"));

        cam = Camera.main;
        if (cam == null) cam = new GameObject("Main Camera", typeof(Camera)) { tag = "MainCamera" }.GetComponent<Camera>();
        cam.orthographic = true;
        cam.transform.SetPositionAndRotation(new Vector3(0, 0, -10), Quaternion.identity);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Palette.Bg;

        sfx = gameObject.AddComponent<AudioSource>();
        sfx.playOnAwake = false;

        hud = gameObject.AddComponent<CoreGuardHud>();
        hud.Build();

        // 難易度ごとのベスト（旧バージョンのベストは NORMAL に引き継ぐ）
        for (int i = 0; i < bests.Length; i++)
            bests[i] = PlayerPrefs.GetInt(Difficulty.All[i].BestKey, 0);
        if (PlayerPrefs.HasKey("CoreGuard_Best"))
        {
            int n = System.Array.FindIndex(Difficulty.All, d => d.Name == "NORMAL");
            bests[n] = Mathf.Max(bests[n], PlayerPrefs.GetInt("CoreGuard_Best", 0));
            PlayerPrefs.SetInt(Difficulty.All[n].BestKey, bests[n]);
            PlayerPrefs.DeleteKey("CoreGuard_Best");
            PlayerPrefs.Save();
        }
        diffIndex = Mathf.Clamp(PlayerPrefs.GetInt("CoreGuard_Difficulty", 1), 0, Difficulty.All.Length - 1);
        best = bests[diffIndex];
        hud.SetDifficulty(Diff);
        BuildWorld();
        ResetBoard();
        ShowTitle();
    }

    SpriteRenderer MakeSr(string name, Sprite sprite, int order, Transform parent = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent != null ? parent : world, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        sr.sharedMaterial = spriteMat;
        return sr;
    }

    RingMesh MakeMesh(string name, int order)
    {
        var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        go.transform.SetParent(world, false);
        var rm = new RingMesh(name);
        go.GetComponent<MeshFilter>().sharedMesh = rm.Mesh;
        var mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = meshMat;
        mr.sortingOrder = order;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return rm;
    }

    void BuildWorld()
    {
        world = new GameObject("World").transform;
        world.SetParent(transform, false);

        // 星空
        for (int i = 0; i < 160; i++)
        {
            var s = MakeSr("Star", SpriteFactory.Glow, -10);
            s.transform.position = new Vector3(Random.Range(-34f, 34f), Random.Range(-20f, 20f), 0);
            s.transform.localScale = Vector3.one * Random.Range(0.12f, 0.35f);
            s.color = new Color(0.75f, 0.85f, 1f, 0.5f);
            stars.Add(s);
            starPhase.Add(Random.Range(0f, 10f));
        }

        bgMesh = MakeMesh("FieldBg", -5);
        laneMesh = MakeMesh("Lane", -4);
        boardMesh = MakeMesh("Board", 0);
        ghostMesh = MakeMesh("Ghost", 1);
        pieceMesh = MakeMesh("Piece", 2);
        coreRingMesh = MakeMesh("CoreRing", 3);
        BuildBackground();

        // コア
        coreGlow = MakeSr("CoreGlow", SpriteFactory.Glow, -6);
        coreGlow.transform.localScale = Vector3.one * (CoreR * 3.2f);
        coreBody = MakeSr("Core", SpriteFactory.Disc, -3);
        coreBody.transform.localScale = Vector3.one * ((CoreR - 0.25f) * 2f);
        coreInner = MakeSr("CoreInner", SpriteFactory.Glow, -2);
        coreInner.transform.localScale = Vector3.one * (CoreR * 1.6f);

        // NEXT プレビュー（コア中央の暗い窓に表示）
        nextWindow = MakeSr("NextWindow", SpriteFactory.Disc, -1);
        nextWindow.transform.localScale = Vector3.one * (NextWindowR * 2f);
        nextWindow.color = new Color(0.02f, 0.04f, 0.1f, 0.78f);
        for (int i = 0; i < 4; i++)
        {
            nextSr[i] = MakeSr("Next", SpriteFactory.Block, 5);
            nextSr[i].transform.localScale = Vector3.one * NextBlock;
        }

        for (int i = 0; i < particles.Length; i++)
        {
            var p = new Particle { sr = MakeSr("Particle", SpriteFactory.Block, 6) };
            p.sr.enabled = false;
            particles[i] = p;
        }
    }

    void BuildBackground()
    {
        var m = bgMesh;
        m.Clear();
        m.Arc(CoreR, OuterR, 0, Mathf.PI * 2f, Palette.GridLine, 96);
        for (int s = 0; s < S; s++)
        for (int r = 0; r < Rings; r++)
        {
            var c = r == Rings - 1 ? Color.Lerp(Palette.Field, Palette.FloorLine, 0.5f) : Palette.Field;
            CellArc(m, s, r, 0.035f, c);
        }
        m.Arc(OuterR, OuterR + 0.1f, 0, Mathf.PI * 2f, Palette.Border, 96);
        m.Apply();
    }

    // セル (s, r) の扇形を d だけ内側に縮めて描く。
    static void CellArc(RingMesh m, int s, int r, float d, Color c)
    {
        float rIn = CoreR + r * RingT, rOut = rIn + RingT;
        float rMid = (rIn + rOut) * 0.5f;
        float a0 = s * SectorAng, a1 = a0 + SectorAng;
        float da = d / rMid;
        m.Arc(rIn + d, rOut - d, a0 + da, a1 - da, c, 5);
    }

    static void DrawBlock(RingMesh m, int s, int r, Color col, bool armor, float alpha = 1f)
    {
        Color A(Color c) { c.a = alpha; return c; }
        CellArc(m, s, r, 0.04f, A(col * 0.5f));
        if (armor)
        {
            CellArc(m, s, r, 0.15f, A(Color.Lerp(col, Color.white, 0.75f)));
            CellArc(m, s, r, 0.24f, A(col * 0.85f));
        }
        else
        {
            CellArc(m, s, r, 0.12f, A(col));
            // 外側の縁に細いハイライト
            float rOut = CoreR + (r + 1) * RingT - 0.12f;
            float rMid = rOut - 0.4f;
            float a0 = s * SectorAng, a1 = a0 + SectorAng, da = 0.12f / rMid;
            m.Arc(rOut - 0.1f, rOut, a0 + da, a1 - da, A(Color.Lerp(col, Color.white, 0.4f)), 5);
        }
    }

    // ------------------------------------------------------------------
    void ResetBoard()
    {
        for (int s = 0; s < S; s++)
        for (int r = 0; r < Rings; r++)
        {
            hp[s, r] = 0;
            armored[s, r] = false;
        }
        // 基準の床リング
        for (int s = 0; s < S; s++)
        {
            hp[s, Rings - 1] = Diff.FloorHp;
            armored[s, Rings - 1] = true;
            colorId[s, Rings - 1] = BaseColor;
        }
        boardDirty = true;
    }

    // メインメニュー（難易度選択）
    void ShowTitle()
    {
        state = State.Title;
        stateTime = 0;
        pieceActive = false;
        foreach (var m in meteors) DestroyMeteor(m);
        meteors.Clear();
        score = 0;
        playTime = 0;
        coreHp = Diff.StartCoreHp;
        ResetBoard();
        hud.ShowMenu(diffIndex, bests);
    }

    void SelectDifficulty(int index)
    {
        index = Mathf.Clamp(index, 0, Difficulty.All.Length - 1);
        if (index == diffIndex) return;
        diffIndex = index;
        best = bests[diffIndex];
        coreHp = Diff.StartCoreHp;
        hud.SetDifficulty(Diff);
        hud.SetMenuSelection(diffIndex);
        ResetBoard(); // 床リングの硬さを反映
        Play(SfxBank.Move, 0.6f);
    }

    static readonly Key[] DigitKeys = { Key.Digit1, Key.Digit2, Key.Digit3, Key.Digit4, Key.Digit5 };
    static readonly Key[] NumpadKeys = { Key.Numpad1, Key.Numpad2, Key.Numpad3, Key.Numpad4, Key.Numpad5 };

    void UpdateTitle(Keyboard kb, Mouse mouse)
    {
        if (stateTime < 0.2f) return; // 直前の入力で即スタートしないように
        int n = Difficulty.All.Length;
        if (kb != null)
        {
            if (kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame || kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame)
                SelectDifficulty((diffIndex + n - 1) % n);
            if (kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame)
                SelectDifficulty((diffIndex + 1) % n);
            for (int i = 0; i < n && i < DigitKeys.Length; i++)
                if (kb[DigitKeys[i]].wasPressedThisFrame || kb[NumpadKeys[i]].wasPressedThisFrame) SelectDifficulty(i);
            if (kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            {
                StartGame();
                return;
            }
        }
        if (mouse != null)
        {
            int hover = hud.MenuCardAt(mouse.position.ReadValue());
            if (hover >= 0 && mouse.delta.ReadValue().sqrMagnitude > 0.01f) SelectDifficulty(hover);
            if (hover >= 0 && mouse.leftButton.wasPressedThisFrame)
            {
                SelectDifficulty(hover);
                StartGame();
            }
        }
    }

    void StartGame()
    {
        ResetBoard();
        foreach (var m in meteors) DestroyMeteor(m);
        meteors.Clear();
        bag.Clear();

        PlayerPrefs.SetInt("CoreGuard_Difficulty", diffIndex);
        PlayerPrefs.Save();
        hud.SetDifficulty(Diff);
        best = bests[diffIndex];
        score = 0;
        coreHp = Diff.StartCoreHp;
        playTime = 0;
        meteorTimer = Diff.FirstMeteorDelay;
        state = State.Playing;
        stateTime = 0;
        hud.HideOverlay();
        hud.ShowMessage($"{Diff.Name}  START!", Diff.Color, 1.2f);
        Play(SfxBank.Start, 0.8f);

        curPos = new Vector2Int(S / 4, 0); // 最初は真上あたりから
        nextType = DrawFromBag();
        NextPiece();
        Debug.Log($"[CoreGuard] Game started (ring mode, {Diff.Name})");
    }

    void GameOver(string reason)
    {
        state = State.GameOver;
        stateTime = 0;
        pieceActive = false;
        bool newBest = score > best;
        if (newBest)
        {
            best = score;
            bests[diffIndex] = best;
            PlayerPrefs.SetInt(Diff.BestKey, best);
            PlayerPrefs.Save();
        }
        Burst(Vector2.zero, Palette.Core, 60, 14f, 1.4f, 0.6f, SpriteFactory.Glow);
        Burst(Vector2.zero, Palette.Warn, 40, 9f, 1.2f, 0.5f, SpriteFactory.Block);
        shake = 1.2f;
        hud.Flash(Color.white, 0.8f);
        Play(SfxBank.GameOver, 0.9f);
        int sec = Mathf.FloorToInt(playTime);
        hud.ShowOverlay("GAME OVER",
            $"<color=#8FA3D9>{reason}</color>\n" +
            $"難易度  <color=#{ColorUtility.ToHtmlStringRGB(Diff.Color)}>{Diff.Name}</color>\n" +
            $"SCORE  <size=56><color=#FFFFFF>{score:N0}</color></size>\n" +
            $"生存時間  {sec / 60:00}:{sec % 60:00}     到達 LV {Level}\n" +
            (newBest ? "<color=#FFD84D>★ NEW BEST ★</color>" : $"<color=#8FA3D9>BEST  {best:N0}</color>"),
            "R / SPACE / クリック でリトライ　　M / ESC でメニューへ", Palette.Warn);
        Debug.Log($"[CoreGuard] Game over ({reason}). difficulty={Diff.Name} score={score} time={playTime:F1}s level={Level}");
    }

    // ------------------------------------------------------------------
    void Update()
    {
        float dt = Time.deltaTime;
        stateTime += dt;
        var kb = Keyboard.current;
        var mouse = Mouse.current;
        bool click = mouse != null && mouse.leftButton.wasPressedThisFrame;

        switch (state)
        {
            case State.Title:
                UpdateTitle(kb, mouse);
                break;

            case State.Playing:
                if (kb != null && (kb.pKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                {
                    state = State.Paused;
                    hud.ShowOverlay("PAUSE", $"難易度  <color=#{ColorUtility.ToHtmlStringRGB(Diff.Color)}>{Diff.Name}</color>",
                        "P / ESC で再開　　M でメニューへ", Palette.Accent);
                    break;
                }
                playTime += dt;
                int lvBefore = Level;
                HandleInput(kb, mouse, dt);
                if (state != State.Playing) break;
                UpdateGravity(dt);
                if (state != State.Playing) break;
                UpdateMeteorSpawn(dt);
                UpdateMeteors(dt);
                if (state == State.Playing && Level != lvBefore)
                {
                    hud.ShowMessage($"LEVEL {Level}  隕石が激しくなる！", Palette.Warn, 1.8f);
                    Play(SfxBank.Warn, 0.8f);
                }
                break;

            case State.Paused:
                if (kb != null && kb.mKey.wasPressedThisFrame)
                    ShowTitle();
                else if (kb != null && (kb.pKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                {
                    state = State.Playing;
                    hud.HideOverlay();
                }
                break;

            case State.GameOver:
                if (stateTime > 1f && kb != null && (kb.mKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame))
                    ShowTitle();
                else if (stateTime > 1f && (click || (kb != null && (kb.rKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame))))
                    StartGame();
                break;
        }

        if (state != State.Paused) UpdateParticles(dt);
        UpdateVisuals(dt);
        hud.SetStats(score, Mathf.Max(best, score), playTime, Level, coreHp, MaxCoreHp);
    }

    // ------------------------------------------------------------------
    // 入力
    void HandleInput(Keyboard kb, Mouse mouse, float dt)
    {
        if (!pieceActive) return;

        if (kb != null)
        {
            // 0: 時計回り（←）, 1: 反時計回り（→）, 2: 外へ加速
            bool[] held =
            {
                kb.leftArrowKey.isPressed || kb.aKey.isPressed,
                kb.rightArrowKey.isPressed || kb.dKey.isPressed,
                kb.upArrowKey.isPressed || kb.wKey.isPressed || kb.downArrowKey.isPressed || kb.sKey.isPressed,
            };
            bool[] pressed =
            {
                kb.leftArrowKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame,
                kb.rightArrowKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame,
                kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame || kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame,
            };
            for (int d = 0; d < 3; d++)
            {
                if (pressed[d])
                {
                    if (d < 2) mouseAim = false;
                    KeyAction(d);
                    holdTime[d] = 0; repTime[d] = 0;
                }
                else if (held[d])
                {
                    holdTime[d] += dt;
                    if (holdTime[d] >= Das)
                    {
                        repTime[d] += dt;
                        while (repTime[d] >= Arr) { repTime[d] -= Arr; KeyAction(d); }
                    }
                }
            }
            if (kb.zKey.wasPressedThisFrame) TryRotate(false);
            if (kb.xKey.wasPressedThisFrame) TryRotate(true);
            if (kb.spaceKey.wasPressedThisFrame) { HardDrop(); return; }
        }

        if (mouse != null)
        {
            if (mouse.delta.ReadValue().sqrMagnitude > 4f) mouseAim = true;
            if (mouseAim)
            {
                Vector2 mp = cam.ScreenToWorldPoint(mouse.position.ReadValue());
                int target = Mathf.Min(S - 1, (int)(AngleOf(mp) / SectorAng));
                aimTimer += dt;
                if (aimTimer >= 0.035f)
                {
                    aimTimer = 0;
                    int diff = ShortDiff(target, curPos.x);
                    if (diff != 0) TryOrbit(diff > 0 ? 1 : -1);
                }
            }
            float scroll = mouse.scroll.ReadValue().y;
            if (scroll > 0.1f) TryRotate(false);
            else if (scroll < -0.1f) TryRotate(true);
            if (mouse.rightButton.wasPressedThisFrame) TryRotate(true);
            if (mouse.leftButton.wasPressedThisFrame) HardDrop();
        }
    }

    void KeyAction(int d)
    {
        if (d == 0) TryOrbit(-1);
        else if (d == 1) TryOrbit(1);
        else if (pieceActive && Valid(curShape, curPos + Vector2Int.up))
        {
            curPos += Vector2Int.up;
            AddScore(1);
            fallTimer = 0;
        }
    }

    void TryOrbit(int dir)
    {
        if (!pieceActive) return;
        var p = new Vector2Int(Wrap(curPos.x + dir), curPos.y);
        if (!Valid(curShape, p)) return;
        curPos = p;
        OnPieceMoved();
        Play(SfxBank.Move, 0.5f);
    }

    void TryRotate(bool cw)
    {
        if (!pieceActive || curType == MinoData.O) return;
        var ns = new Vector2Int[4];
        for (int i = 0; i < 4; i++)
        {
            var c = curShape[i];
            ns[i] = cw ? new Vector2Int(c.y, -c.x) : new Vector2Int(-c.y, c.x);
        }
        Vector2Int[] kicks =
        {
            Vector2Int.zero, Vector2Int.right, Vector2Int.left, Vector2Int.down,
            Vector2Int.right * 2, Vector2Int.left * 2, Vector2Int.up, new(1, -1), new(-1, -1),
        };
        foreach (var k in kicks)
        {
            var p = new Vector2Int(Wrap(curPos.x + k.x), curPos.y + k.y);
            if (!Valid(ns, p)) continue;
            curShape = ns;
            curPos = p;
            OnPieceMoved();
            Play(SfxBank.Rotate, 0.6f);
            return;
        }
    }

    void HardDrop()
    {
        if (!pieceActive) return;
        int dist = 0;
        while (Valid(curShape, curPos + Vector2Int.up)) { curPos += Vector2Int.up; dist++; }
        AddScore(dist * 2);
        shake = Mathf.Max(shake, 0.12f);
        foreach (var c in curShape)
            Burst(CellCenter(Wrap(curPos.x + c.x), curPos.y + c.y), ColorOf(curType), 2, 3f, 0.35f, 0.25f, SpriteFactory.Glow);
        Play(SfxBank.Drop, 0.8f);
        LockPiece();
    }

    void OnPieceMoved()
    {
        if (!Valid(curShape, curPos + Vector2Int.up) && lockResets < MaxLockResets)
        {
            lockTimer = 0;
            lockResets++;
        }
    }

    // ------------------------------------------------------------------
    // ミノ
    int DrawFromBag()
    {
        if (bag.Count == 0)
        {
            for (int i = 0; i < MinoData.Count; i++) bag.Add(i);
            for (int i = bag.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (bag[i], bag[j]) = (bag[j], bag[i]);
            }
        }
        int t = bag[0];
        bag.RemoveAt(0);
        return t;
    }

    void NextPiece()
    {
        curType = nextType;
        nextType = DrawFromBag();
        if (!SpawnPiece(curType, curPos.x))
        {
            pieceActive = false;
            GameOver("コアの周りが埋まり、ミノを出せなくなった");
        }
    }

    bool SpawnPiece(int type, int sector)
    {
        // 近いセクターから順に、コアのすぐ外側に出せる場所と向きを探す
        for (int k = 0; k <= S / 2; k++)
        foreach (int sign in k == 0 ? new[] { 1 } : new[] { 1, -1 })
        {
            var shape = (Vector2Int[])MinoData.Shapes[type].Clone();
            for (int rot = 0; rot < 4; rot++)
            {
                if (rot > 0)
                    for (int i = 0; i < 4; i++) shape[i] = new Vector2Int(shape[i].y, -shape[i].x);
                int minY = int.MaxValue;
                foreach (var c in shape) minY = Mathf.Min(minY, c.y);
                var p = new Vector2Int(Wrap(sector + k * sign), -minY);
                if (!Valid(shape, p)) continue;
                curType = type;
                curShape = (Vector2Int[])shape.Clone();
                curPos = p;
                pieceActive = true;
                fallTimer = 0;
                lockTimer = 0;
                lockResets = 0;
                return true;
            }
        }
        return false;
    }

    bool Valid(Vector2Int[] shape, Vector2Int pos)
    {
        foreach (var c in shape)
        {
            int r = pos.y + c.y;
            if (r < 0 || r >= Rings) return false;
            if (hp[Wrap(pos.x + c.x), r] > 0) return false;
        }
        return true;
    }

    bool PieceAt(int sector, int ring)
    {
        if (!pieceActive) return false;
        foreach (var c in curShape)
            if (curPos.y + c.y == ring && Wrap(curPos.x + c.x) == sector) return true;
        return false;
    }

    void UpdateGravity(float dt)
    {
        if (!pieceActive) return;
        if (!Valid(curShape, curPos + Vector2Int.up))
        {
            lockTimer += dt;
            if (lockTimer >= LockDelay) LockPiece();
        }
        else
        {
            lockTimer = 0;
            fallTimer += dt;
            if (fallTimer >= FallInterval)
            {
                fallTimer = 0;
                curPos += Vector2Int.up;
            }
        }
    }

    void LockPiece()
    {
        var placedRings = new HashSet<int>();
        foreach (var c in curShape)
        {
            int s = Wrap(curPos.x + c.x), r = curPos.y + c.y;
            placedRings.Add(r);
            hp[s, r] = 1;
            colorId[s, r] = curType;
            armored[s, r] = false;
            Burst(CellCenter(s, r), ColorOf(curType), 2, 2.5f, 0.3f, 0.22f, SpriteFactory.Block);
        }
        boardDirty = true;
        AddScore(10 * 4);
        Play(SfxBank.Lock, 0.7f);
        pieceActive = false;
        CheckRings(placedRings);
        if (state == State.Playing) NextPiece();
    }

    // リング 1 周の完成チェック：完成したリングは圧縮されて消え、内側のブロックが外へ詰まる。
    // 代わりに床リング（一番外側）の耐久が上がり、コアが回復する。
    void CheckRings(HashSet<int> placedRings)
    {
        var cleared = new List<int>();
        foreach (int r in placedRings)
        {
            bool full = true;
            for (int s = 0; s < S && full; s++) full = hp[s, r] > 0;
            if (full) cleared.Add(r);
        }
        if (cleared.Count == 0) return;

        foreach (int r in cleared)
            for (int s = 0; s < S; s++)
            {
                Burst(CellCenter(s, r), Color.Lerp(ColorOf(colorId[s, r]), Color.white, 0.5f), 2, 4f, 0.6f, 0.4f, SpriteFactory.Glow);
                hp[s, r] = 0;
                armored[s, r] = false;
            }
        for (int s = 0; s < S; s++)
        {
            Compact(s);
            int f = Rings - 1;
            if (hp[s, f] <= 0) continue;
            armored[s, f] = true;
            hp[s, f] = Mathf.Clamp(hp[s, f] + cleared.Count, Diff.FloorHp, MaxArmorHp);
            Burst(CellCenter(s, f), Color.white, 1, 1.5f, 0.5f, 0.35f, SpriteFactory.Glow);
        }

        int n = cleared.Count;
        int bonus = Mathf.RoundToInt(new[] { 0, 1000, 2500, 4500, 7000 }[Mathf.Min(n, 4)] * Diff.ScoreMult);
        score += bonus;
        coreHp = Mathf.Min(MaxCoreHp, coreHp + 1);
        boardDirty = true;
        hud.ShowMessage((n > 1 ? $"RING x{n}!" : "RING CLEAR!") + $"  床リング強化＋コア回復  +{bonus:N0}", Palette.Core, 1.8f);
        hud.Flash(Palette.Core, 0.35f);
        shake = Mathf.Max(shake, 0.25f);
        Burst(Vector2.zero, Palette.Core, 40, 10f, 1f, 0.5f, SpriteFactory.Glow);
        Play(SfxBank.Ring, 0.9f);
        Debug.Log($"[CoreGuard] rings cleared={n} bonus={bonus}");
    }

    // ダメージ。壊れたら true。
    bool DamageCell(int s, int r, int amount)
    {
        if (r < 0 || r >= Rings) return false;
        s = Wrap(s);
        if (hp[s, r] <= 0) return false;
        hp[s, r] -= amount;
        boardDirty = true;
        var pos = CellCenter(s, r);
        if (hp[s, r] > 0)
        {
            Burst(pos, Color.white, 3, 3f, 0.3f, 0.2f, SpriteFactory.Glow);
            return false;
        }
        hp[s, r] = 0;
        armored[s, r] = false;
        Burst(pos, ColorOf(colorId[s, r]), 6, 5f, 0.6f, 0.32f, SpriteFactory.Block);
        return true;
    }

    // 列（セクター）のブロックを外側へ詰める
    void Compact(int s)
    {
        int write = Rings - 1;
        for (int r = Rings - 1; r >= 0; r--)
        {
            if (hp[s, r] <= 0) continue;
            if (r != write)
            {
                hp[s, write] = hp[s, r];
                colorId[s, write] = colorId[s, r];
                armored[s, write] = armored[s, r];
                hp[s, r] = 0;
                armored[s, r] = false;
            }
            write--;
        }
        boardDirty = true;
    }

    void AfterBoardDamaged(List<int> destroyedSectors)
    {
        foreach (int s in destroyedSectors) Compact(s);
        // 詰めた結果、操作中ミノと重なったら内側へ逃がす
        if (pieceActive && !Valid(curShape, curPos))
        {
            for (int k = 1; k <= Rings; k++)
            {
                var p = curPos + Vector2Int.down * k;
                if (Valid(curShape, p)) { curPos = p; return; }
            }
            pieceActive = false;
            NextPiece();
        }
    }

    // ------------------------------------------------------------------
    // 隕石
    void UpdateMeteorSpawn(float dt)
    {
        meteorTimer -= dt;
        if (meteorTimer > 0) return;
        meteorTimer = MeteorInterval * Random.Range(0.75f, 1.25f);
        SpawnMeteor();
    }

    void SpawnMeteor()
    {
        float ang = Random.value * Mathf.PI * 2f;
        var start = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * MeteorSpawnDist;
        var target = Random.insideUnitCircle * 1.5f;
        bool big = Random.value < BigChance;
        float speed = MeteorSpeed * (big ? 0.75f : 1f) * Random.Range(0.9f, 1.1f);
        var vel = (target - start).normalized * speed;

        var go = new GameObject(big ? "BigMeteor" : "Meteor");
        go.transform.SetParent(world, false);
        go.transform.position = start;
        float size = big ? 1.25f : 0.75f;

        var body = go.AddComponent<SpriteRenderer>();
        body.sprite = SpriteFactory.Disc;
        body.sharedMaterial = spriteMat;
        body.sortingOrder = 5;
        body.color = Color.Lerp(Palette.Meteor, Palette.MeteorHot, 0.4f);
        go.transform.localScale = Vector3.one * size;
        var glow = MakeSr("Glow", SpriteFactory.Glow, 4, go.transform);
        glow.color = new Color(Palette.Meteor.r, Palette.Meteor.g, Palette.Meteor.b, 0.55f);
        glow.transform.localScale = Vector3.one * 2.6f;

        var trail = go.AddComponent<TrailRenderer>();
        trail.sharedMaterial = spriteMat;
        trail.time = 0.45f;
        trail.startWidth = size * 0.8f;
        trail.endWidth = 0f;
        trail.numCapVertices = 4;
        trail.sortingOrder = 4;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(Palette.MeteorHot, 0), new GradientColorKey(Palette.Meteor, 0.5f), new GradientColorKey(Palette.Warn, 1) },
            new[] { new GradientAlphaKey(0.9f, 0), new GradientAlphaKey(0f, 1) });
        trail.colorGradient = grad;

        // 盤面に入る位置に警告マーカー
        float B = OuterR + 1.0f;
        var p = start;
        var stepV = vel.normalized * 0.1f;
        for (int i = 0; i < 1000 && p.magnitude > B; i++) p += stepV;
        var marker = MakeSr("Warning", SpriteFactory.Triangle, 7);
        marker.transform.position = p;
        marker.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(vel.y, vel.x) * Mathf.Rad2Deg - 90f);
        marker.transform.localScale = Vector3.one * (big ? 1.3f : 0.85f);
        marker.color = Palette.Warn;

        meteors.Add(new Meteor { pos = start, vel = vel, big = big, tr = go.transform, marker = marker });
        Play(SfxBank.Warn, 0.5f);
    }

    void UpdateMeteors(float dt)
    {
        float B = OuterR + 1.0f;
        for (int i = meteors.Count - 1; i >= 0; i--)
        {
            if (i >= meteors.Count) continue;
            var m = meteors[i];
            float travel = m.vel.magnitude * dt;
            int steps = Mathf.Max(1, Mathf.CeilToInt(travel / 0.15f));
            bool hit = false;
            for (int s = 0; s < steps && !hit; s++)
            {
                m.pos += m.vel * (dt / steps);
                hit = CheckMeteorHit(m);
                if (state != State.Playing) return; // コア破壊でゲームオーバー
            }
            if (hit || (m.pos.sqrMagnitude > 34f * 34f && Vector2.Dot(m.pos, m.vel) > 0))
            {
                DestroyMeteor(m);
                meteors.Remove(m);
                continue;
            }
            m.tr.position = m.pos;
            if (m.pos.magnitude <= B) m.entered = true;
            m.marker.enabled = !m.entered;
            if (m.marker.enabled)
            {
                var c = Palette.Warn;
                c.a = 0.45f + 0.55f * Mathf.Abs(Mathf.Sin(Time.time * 10f));
                m.marker.color = c;
            }
        }
    }

    bool CheckMeteorHit(Meteor m)
    {
        if (m.pos.magnitude < CoreR)
        {
            CoreHit(m);
            return true;
        }
        if (!ToCell(m.pos, out int s, out int r)) return false;

        // 操作中のミノは盾になる
        if (PieceAt(s, r))
        {
            int before = score;
            AddScore(25);
            Burst(m.pos, Color.white, 12, 6f, 0.4f, 0.3f, SpriteFactory.Glow);
            shake = Mathf.Max(shake, 0.15f);
            hud.ShowMessage($"BLOCK! +{score - before}", Palette.Accent, 0.8f);
            Play(SfxBank.Impact, 0.6f);
            return true;
        }
        if (hp[s, r] <= 0) return false;

        var destroyed = new List<int>();
        if (DamageCell(s, r, 1)) destroyed.Add(s);
        if (m.big)
        {
            if (DamageCell(s + 1, r, 1)) destroyed.Add(Wrap(s + 1));
            if (DamageCell(s - 1, r, 1)) destroyed.Add(Wrap(s - 1));
            if (DamageCell(s, r - 1, 1) && !destroyed.Contains(s)) destroyed.Add(s);
        }
        Burst(m.pos, Palette.MeteorHot, m.big ? 18 : 10, m.big ? 8f : 6f, 0.5f, 0.3f, SpriteFactory.Glow);
        shake = Mathf.Max(shake, m.big ? 0.35f : 0.15f);
        Play(SfxBank.Impact, m.big ? 1f : 0.7f);
        AfterBoardDamaged(destroyed);
        return true;
    }

    void CoreHit(Meteor m)
    {
        coreHp -= m.big ? 2 : 1;
        coreFlash = 1f;
        shake = Mathf.Max(shake, 0.7f);
        hud.Flash(Palette.Warn, 0.45f);
        Burst(m.pos, Palette.MeteorHot, 30, 10f, 0.8f, 0.45f, SpriteFactory.Glow);
        Play(SfxBank.CoreHit, 1f);
        Debug.Log($"[CoreGuard] Core hit! hp={coreHp}");
        if (coreHp <= 0)
        {
            coreHp = 0;
            foreach (var other in meteors) DestroyMeteor(other);
            meteors.Clear();
            GameOver("コアが破壊された");
        }
        else
        {
            hud.ShowMessage("コアに被弾！", Palette.Warn, 1.0f);
        }
    }

    void DestroyMeteor(Meteor m)
    {
        if (m.marker != null) Destroy(m.marker.gameObject);
        if (m.tr != null) Destroy(m.tr.gameObject);
    }

    // ------------------------------------------------------------------
    // 演出
    void Burst(Vector2 pos, Color col, int count, float speed, float life, float size, Sprite sprite)
    {
        for (int k = 0; k < count; k++)
        {
            var p = particles[particleCursor];
            particleCursor = (particleCursor + 1) % particles.Length;
            p.sr.enabled = true;
            p.sr.sprite = sprite;
            p.sr.color = col;
            p.vel = Random.insideUnitCircle.normalized * speed * Random.Range(0.3f, 1f);
            p.maxLife = p.life = life * Random.Range(0.6f, 1f);
            p.size = size * Random.Range(0.6f, 1.2f);
            p.sr.transform.position = pos;
            p.sr.transform.rotation = Quaternion.Euler(0, 0, Random.Range(0, 360f));
        }
    }

    void UpdateParticles(float dt)
    {
        foreach (var p in particles)
        {
            if (!p.sr.enabled) continue;
            p.life -= dt;
            if (p.life <= 0) { p.sr.enabled = false; continue; }
            var t = p.sr.transform;
            t.position += (Vector3)(p.vel * dt);
            p.vel *= 1f - Mathf.Min(1f, 3f * dt);
            float k = p.life / p.maxLife;
            t.localScale = Vector3.one * (p.size * k);
            var c = p.sr.color; c.a = k; p.sr.color = c;
        }
    }

    void UpdateVisuals(float dt)
    {
        // カメラ（盤面＋隕石が見える余白＋左右の HUD が収まるサイズ）
        float size = Mathf.Max(OuterR + 3.3f, (OuterR + 10f) / Mathf.Max(0.5f, cam.aspect));
        cam.orthographicSize = size;
        shake = Mathf.MoveTowards(shake, 0, dt * 2.2f);
        var off = Random.insideUnitCircle * (shake * shake * 0.8f);
        cam.transform.position = new Vector3(off.x, off.y, -10);

        for (int i = 0; i < stars.Count; i++)
        {
            var c = stars[i].color;
            c.a = 0.25f + 0.25f * Mathf.Sin(Time.time * 1.3f + starPhase[i]);
            stars[i].color = c;
        }

        // 盤面
        if (boardDirty)
        {
            boardDirty = false;
            boardMesh.Clear();
            for (int s = 0; s < S; s++)
            for (int r = 0; r < Rings; r++)
            {
                int h = hp[s, r];
                if (h <= 0) continue;
                var col = ColorOf(colorId[s, r]);
                if (armored[s, r])
                {
                    float k = Mathf.Lerp(0.5f, 1.15f, (h - 1) / (float)(MaxArmorHp - 1));
                    col = new Color(col.r * k, col.g * k, col.b * k, 1);
                }
                DrawBlock(boardMesh, s, r, col, armored[s, r]);
            }
            boardMesh.Apply();
        }

        // コア
        coreFlash = Mathf.MoveTowards(coreFlash, 0, dt * 3f);
        var coreCol = coreHp >= 3 ? Palette.Core : coreHp == 2 ? Palette.Meteor : Palette.Warn;
        float pulse = 1f + 0.04f * Mathf.Sin(Time.time * (coreHp <= 1 ? 9f : 3f));
        var bodyCol = Color.Lerp(coreCol * 0.45f, Color.white, coreFlash); bodyCol.a = 1;
        coreBody.color = bodyCol;
        coreGlow.color = new Color(coreCol.r, coreCol.g, coreCol.b, 0.22f + 0.3f * coreFlash);
        coreGlow.transform.localScale = Vector3.one * (CoreR * 3.2f * pulse);
        coreInner.color = new Color(coreCol.r, coreCol.g, coreCol.b, 0.8f);
        coreInner.transform.localScale = Vector3.one * (CoreR * 1.6f * pulse);
        coreRingMesh.Clear();
        coreRingMesh.Arc(CoreR - 0.22f, CoreR - 0.06f, 0, Mathf.PI * 2f, Color.Lerp(coreCol, Color.white, 0.3f), 96);
        // HP 目盛り
        for (int i = 0; i < MaxCoreHp; i++)
        {
            float a0 = Mathf.PI * 0.5f + (i - MaxCoreHp * 0.5f) * 0.3f + 0.03f;
            var c = i < coreHp ? Color.white : new Color(1, 1, 1, 0.15f);
            coreRingMesh.Arc(CoreR * 0.45f, CoreR * 0.6f, a0, a0 + 0.24f, c, 4);
        }
        bool showNext = state == State.Playing || state == State.Paused;
        if (showNext)
        {
            var wc = Color.Lerp(coreCol, Color.white, 0.2f); wc.a = 0.45f;
            coreRingMesh.Arc(NextWindowR - 0.05f, NextWindowR, 0, Mathf.PI * 2f, wc, 64);
        }
        coreRingMesh.Apply();

        // 操作中ミノ・ゴースト・狙っている列
        laneMesh.Clear();
        ghostMesh.Clear();
        pieceMesh.Clear();
        bool showPiece = pieceActive && state != State.GameOver;
        if (showPiece)
        {
            var ghost = curPos;
            while (Valid(curShape, ghost + Vector2Int.up)) ghost += Vector2Int.up;
            var pc = ColorOf(curType);
            float lockBlink = lockTimer > 0 ? 0.75f + 0.25f * Mathf.Cos(lockTimer * 30f) : 1f;
            var drawn = new HashSet<int>();
            foreach (var c in curShape)
            {
                int s = Wrap(curPos.x + c.x);
                if (drawn.Add(s))
                {
                    var lc = Palette.Accent; lc.a = 0.07f;
                    laneMesh.Arc(CoreR, OuterR, s * SectorAng, (s + 1) * SectorAng, lc, 3);
                }
                if (ghost != curPos) DrawBlock(ghostMesh, Wrap(ghost.x + c.x), ghost.y + c.y, pc, false, 0.25f);
                DrawBlock(pieceMesh, s, curPos.y + c.y, new Color(pc.r * lockBlink, pc.g * lockBlink, pc.b * lockBlink, 1), false);
            }
        }
        laneMesh.Apply();
        ghostMesh.Apply();
        pieceMesh.Apply();

        // NEXT プレビュー（コア中央）
        nextWindow.enabled = showNext;
        var shape = MinoData.Shapes[nextType];
        Vector2 mn = new(99, 99), mx = new(-99, -99);
        foreach (var c in shape) { mn = Vector2.Min(mn, c); mx = Vector2.Max(mx, c); }
        var center = (mn + mx) * 0.5f;
        for (int i = 0; i < 4; i++)
        {
            nextSr[i].enabled = showNext;
            nextSr[i].transform.position = new Vector3(0, NextY, 0) + (Vector3)((shape[i] - center) * NextBlock);
            nextSr[i].color = ColorOf(nextType);
        }
        var label = hud.NextLabel;
        label.enabled = showNext;
        if (showNext) label.rectTransform.position = cam.WorldToScreenPoint(new Vector3(0, NextLabelY, 0));
    }

    void Play(AudioClip clip, float vol)
    {
        if (clip != null) sfx.PlayOneShot(clip, vol);
    }
}
