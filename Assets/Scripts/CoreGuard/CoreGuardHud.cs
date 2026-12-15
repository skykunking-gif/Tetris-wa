using UnityEngine;
using UnityEngine.UI;

// uGUI の HUD を実行時に組み立てる。
public class CoreGuardHud : MonoBehaviour
{
    Font font;
    Text scoreText, bestText, timeText, coreText, msgText;
    Image flash;
    GameObject overlay;
    Text overlayTitle, overlayBody, overlayHint;
    Text diffText;
    public Text NextLabel { get; private set; }

    // メインメニュー（難易度選択）
    class Card
    {
        public RectTransform rt;
        public Image border, bg;
        public Text name, best;
        public Color color;
    }
    GameObject menuRoot;
    Text menuHint;
    readonly System.Collections.Generic.List<Card> cards = new();
    int menuSel;

    float msgT = 99f, msgDur = 1f;
    float flashA;
    Color flashColor;

    int lastScore = -1, lastBest = -1, lastSec = -1, lastLevel = -1, lastCore = -1, lastMaxCore = -1;

    public void Build()
    {
        // WebGL では OS フォントが使えないため、同梱フォント（Noto Sans JP, ゲーム内文字のみのサブセット）を使う。
        // 新しい日本語テキストを足したら Resources/Fonts のサブセットを作り直すこと。
        font = Resources.Load<Font>("Fonts/NotoSansJP-Subset");
        if (font == null)
            font = Font.CreateDynamicFontFromOSFont(new[] { "Meiryo UI", "Yu Gothic UI", "Meiryo", "MS Gothic", "Arial" }, 32);

        var cgo = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler));
        cgo.transform.SetParent(transform, false);
        var canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var sc = cgo.GetComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080);
        sc.matchWidthOrHeight = 1f;
        var root = cgo.transform;

        // 左パネル: スコア類
        var tl = new Vector2(0, 1);
        Panel(root, tl, new Vector2(24, -24), new Vector2(330, 350));
        MakeText(root, "CORE GUARD", 34, Palette.Gold, tl, new Vector2(46, -38), new Vector2(300, 44), FontStyle.Bold);
        MakeText(root, "SCORE", 20, Palette.TextDim, tl, new Vector2(46, -92), new Vector2(300, 26));
        diffText = MakeText(root, "", 20, Palette.Text, tl, new Vector2(46, -92), new Vector2(284, 26), FontStyle.Bold, null, TextAnchor.UpperRight);
        scoreText = MakeText(root, "0", 52, Palette.Text, tl, new Vector2(46, -114), new Vector2(300, 62), FontStyle.Bold);
        bestText = MakeText(root, "", 24, Palette.TextDim, tl, new Vector2(46, -186), new Vector2(300, 30));
        timeText = MakeText(root, "", 24, Palette.Text, tl, new Vector2(46, -222), new Vector2(300, 30));
        MakeText(root, "CORE", 20, Palette.TextDim, tl, new Vector2(46, -266), new Vector2(300, 26));
        coreText = MakeText(root, "", 36, Palette.Core, tl, new Vector2(46, -290), new Vector2(300, 44));

        // 左下: 操作説明
        var bl = new Vector2(0, 0);
        Panel(root, bl, new Vector2(24, 24), new Vector2(470, 250), new Vector2(0, 0));
        var help = MakeText(root,
            "<color=#FFD84D>← → / A D</color>  コアの周りを回る\n" +
            "<color=#FFD84D>↑ ↓ / W S</color>  外へ加速\n" +
            "<color=#FFD84D>Z / X</color>  回転\n" +
            "<color=#FFD84D>SPACE</color>  一気に発射\n" +
            "<color=#FFD84D>マウス</color>  向けて狙う\n" +
            "   左クリック 発射 ／ 右クリック 回転\n" +
            "<color=#FFD84D>P</color>  ポーズ",
            21, Palette.Text, bl, new Vector2(46, 40), new Vector2(440, 220), FontStyle.Normal, new Vector2(0, 0));
        help.lineSpacing = 1.05f;

        // 右パネル: ルール（NEXT はコア中央に表示）
        var tr = new Vector2(1, 1);
        Panel(root, tr, new Vector2(-24, -24), new Vector2(330, 280), new Vector2(1, 1));
        MakeText(root,
            "ミノはコアから外へ飛び、\n床リングの内側に積もる\n\n" +
            "リングを<color=#FFD84D>1周</color>埋めると圧縮\n  → 床リング強化＋コア回復\n\n" +
            "<color=#FF7A3D>隕石</color>が壁を貫通すると\nコアにダメージ",
            21, Palette.Text, tr, new Vector2(-46, -46), new Vector2(286, 220), FontStyle.Normal, new Vector2(1, 1), TextAnchor.UpperLeft);

        // コア中央の NEXT ラベル（位置はゲーム側が毎フレーム、コアのスクリーン座標に合わせる）
        NextLabel = MakeText(root, "NEXT", 16, Palette.TextDim, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(120, 22), FontStyle.Bold, new Vector2(0.5f, 0.5f), TextAnchor.MiddleCenter);

        // 中央上: メッセージ
        msgText = MakeText(root, "", 46, Palette.Gold, new Vector2(0.5f, 1), new Vector2(0, -70), new Vector2(1200, 80), FontStyle.Bold, new Vector2(0.5f, 1), TextAnchor.MiddleCenter);
        msgText.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.6f);

        // 画面フラッシュ
        flash = FullImage(root, "Flash", new Color(1, 1, 1, 0));

        // オーバーレイ（タイトル / ポーズ / ゲームオーバー）
        var ov = FullImage(root, "Overlay", new Color(0.02f, 0.03f, 0.08f, 0.72f));
        overlay = ov.gameObject;
        var c = new Vector2(0.5f, 0.5f);
        overlayTitle = MakeText(ov.transform, "", 120, Palette.Gold, c, new Vector2(0, 170), new Vector2(1400, 150), FontStyle.Bold, c, TextAnchor.MiddleCenter);
        overlayTitle.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.7f);
        overlayBody = MakeText(ov.transform, "", 32, Palette.Text, c, new Vector2(0, -10), new Vector2(1400, 220), FontStyle.Normal, c, TextAnchor.MiddleCenter);
        overlayBody.lineSpacing = 1.15f;
        overlayHint = MakeText(ov.transform, "", 34, Palette.Accent, c, new Vector2(0, -190), new Vector2(1400, 60), FontStyle.Bold, c, TextAnchor.MiddleCenter);

        BuildMenu(ov.transform);
    }

    void BuildMenu(Transform parent)
    {
        menuRoot = new GameObject("Menu", typeof(RectTransform));
        menuRoot.transform.SetParent(parent, false);
        var mrt = (RectTransform)menuRoot.transform;
        mrt.anchorMin = Vector2.zero; mrt.anchorMax = Vector2.one;
        mrt.offsetMin = mrt.offsetMax = Vector2.zero;
        var root = menuRoot.transform;
        var c = new Vector2(0.5f, 0.5f);

        var title = MakeText(root, "CORE GUARD", 120, Palette.Gold, c, new Vector2(0, 345), new Vector2(1400, 150), FontStyle.Bold, c, TextAnchor.MiddleCenter);
        title.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.7f);
        var body = MakeText(root,
            "ミノはコアから外へ飛び出し、床リングの内側に積み重なる。外から来る隕石が壁を削っていく。\n" +
            "<color=#8FA3D9>リングを1周埋めると圧縮 → 床リング強化＋コア回復 ／ 壁を貫かれるとコアにダメージ</color>\n\n" +
            "<color=#FFD84D>難易度を選んでください</color>",
            26, Palette.Text, c, new Vector2(0, 195), new Vector2(1400, 140), FontStyle.Normal, c, TextAnchor.MiddleCenter);
        body.lineSpacing = 1.15f;

        var diffs = Difficulty.All;
        const float cardW = 310, cardH = 290, gap = 30;
        for (int i = 0; i < diffs.Length; i++)
        {
            var d = diffs[i];
            float x = (i - (diffs.Length - 1) * 0.5f) * (cardW + gap);

            var go = new GameObject("Card_" + d.Name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(root, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = c;
            rt.anchoredPosition = new Vector2(x, -40);
            rt.sizeDelta = new Vector2(cardW, cardH);
            var border = go.GetComponent<Image>();
            border.raycastTarget = false;

            var bgGo = new GameObject("Bg", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(rt, false);
            var brt = bgGo.GetComponent<RectTransform>();
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
            brt.offsetMin = new Vector2(4, 4); brt.offsetMax = new Vector2(-4, -4);
            var bg = bgGo.GetComponent<Image>();
            bg.raycastTarget = false;

            var top = new Vector2(0.5f, 1);
            MakeText(rt, $"{i + 1}", 18, Palette.TextDim, new Vector2(0, 1), new Vector2(16, -12), new Vector2(40, 24));
            var name = MakeText(rt, d.Name, 44, d.Color, top, new Vector2(0, -20), new Vector2(cardW, 52), FontStyle.Bold, top, TextAnchor.MiddleCenter);
            MakeText(rt, d.Label, 22, Palette.TextDim, top, new Vector2(0, -74), new Vector2(cardW, 28), FontStyle.Normal, top, TextAnchor.MiddleCenter);
            var desc = MakeText(rt, d.Desc, 20, Palette.Text, top, new Vector2(0, -116), new Vector2(cardW - 24, 90), FontStyle.Normal, top, TextAnchor.UpperCenter);
            desc.lineSpacing = 1.1f;
            MakeText(rt, $"SCORE ×{d.ScoreMult:0.#}", 22, Palette.Gold, top, new Vector2(0, -212), new Vector2(cardW, 28), FontStyle.Bold, top, TextAnchor.MiddleCenter);
            var best = MakeText(rt, "", 20, Palette.TextDim, top, new Vector2(0, -246), new Vector2(cardW, 26), FontStyle.Normal, top, TextAnchor.MiddleCenter);

            cards.Add(new Card { rt = rt, border = border, bg = bg, name = name, best = best, color = d.Color });
        }

        menuHint = MakeText(root, "← → / 1〜4 で選択　　SPACE / ENTER / クリック でスタート", 30, Palette.Accent, c, new Vector2(0, -260), new Vector2(1400, 50), FontStyle.Bold, c, TextAnchor.MiddleCenter);
        menuRoot.SetActive(false);
    }

    // メインメニューを表示。bests は難易度ごとのベストスコア。
    public void ShowMenu(int selected, int[] bests)
    {
        overlay.SetActive(true);
        overlayTitle.gameObject.SetActive(false);
        overlayBody.gameObject.SetActive(false);
        overlayHint.gameObject.SetActive(false);
        menuRoot.SetActive(true);
        for (int i = 0; i < cards.Count; i++)
            cards[i].best.text = bests[i] > 0 ? $"BEST  {bests[i]:N0}" : "BEST  ---";
        SetMenuSelection(selected, true);
    }

    public void SetMenuSelection(int sel, bool snap = false)
    {
        menuSel = sel;
        for (int i = 0; i < cards.Count; i++)
        {
            var cd = cards[i];
            bool on = i == sel;
            cd.border.color = on ? cd.color : new Color(0.23f, 0.30f, 0.55f, 0.8f);
            cd.bg.color = on ? Color.Lerp(new Color(0.03f, 0.05f, 0.14f, 0.95f), cd.color, 0.18f) : new Color(0.03f, 0.05f, 0.14f, 0.9f);
            var nc = cd.color; nc.a = on ? 1f : 0.55f; cd.name.color = nc;
            if (snap) cd.rt.localScale = Vector3.one * (on ? 1.06f : 1f);
        }
    }

    // 画面座標にあるカードの番号（無ければ -1）
    public int MenuCardAt(Vector2 screenPos)
    {
        if (menuRoot == null || !menuRoot.activeInHierarchy) return -1;
        for (int i = 0; i < cards.Count; i++)
            if (RectTransformUtility.RectangleContainsScreenPoint(cards[i].rt, screenPos, null)) return i;
        return -1;
    }

    public void SetDifficulty(Difficulty d)
    {
        diffText.text = d.Name;
        diffText.color = d.Color;
    }

    void Update()
    {
        float dt = Time.unscaledDeltaTime;
        msgT += dt;
        if (msgText != null)
        {
            float a = msgT < msgDur - 0.4f ? 1f : Mathf.Clamp01((msgDur - msgT) / 0.4f);
            var col = msgText.color; col.a = a; msgText.color = col;
            msgText.transform.localScale = Vector3.one * (1f + 0.35f * Mathf.Exp(-msgT * 12f));
        }
        if (flash != null)
        {
            flashA = Mathf.MoveTowards(flashA, 0, dt * 2.5f);
            flashColor.a = flashA;
            flash.color = flashColor;
        }
        if (overlayHint != null && overlay.activeSelf)
        {
            var hc = overlayHint.color; hc.a = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f); overlayHint.color = hc;
        }
        if (menuRoot != null && menuRoot.activeInHierarchy)
        {
            var hc = menuHint.color; hc.a = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 4f); menuHint.color = hc;
            for (int i = 0; i < cards.Count; i++)
            {
                float target = i == menuSel ? 1.06f + 0.012f * Mathf.Sin(Time.unscaledTime * 5f) : 1f;
                var rt = cards[i].rt;
                rt.localScale = Vector3.one * Mathf.Lerp(rt.localScale.x, target, 1f - Mathf.Exp(-dt * 14f));
            }
        }
    }

    public void SetStats(int score, int best, float time, int level, int coreHp, int maxCore)
    {
        if (score != lastScore) { lastScore = score; scoreText.text = score.ToString("N0"); }
        if (best != lastBest) { lastBest = best; bestText.text = "BEST  " + best.ToString("N0"); }
        int sec = Mathf.FloorToInt(time);
        if (sec != lastSec || level != lastLevel)
        {
            lastSec = sec; lastLevel = level;
            timeText.text = $"TIME  {sec / 60:00}:{sec % 60:00}     <color=#FFD84D>LV {level}</color>";
        }
        if (coreHp != lastCore || maxCore != lastMaxCore)
        {
            lastCore = coreHp; lastMaxCore = maxCore;
            string s = "";
            for (int i = 0; i < maxCore; i++) s += i < coreHp ? "■" : "<color=#33406E>■</color>";
            coreText.text = s;
            coreText.color = coreHp <= 1 ? Palette.Warn : Palette.Core;
        }
    }

    public void ShowMessage(string text, Color color, float duration = 1.4f)
    {
        msgText.text = text;
        msgText.color = color;
        msgT = 0;
        msgDur = duration;
    }

    public void Flash(Color c, float alpha)
    {
        flashColor = c;
        flashA = Mathf.Max(flashA, alpha);
    }

    public void ShowOverlay(string title, string body, string hint, Color titleColor)
    {
        overlay.SetActive(true);
        menuRoot.SetActive(false);
        overlayTitle.gameObject.SetActive(true);
        overlayBody.gameObject.SetActive(true);
        overlayHint.gameObject.SetActive(true);
        overlayTitle.text = title;
        overlayTitle.color = titleColor;
        overlayBody.text = body;
        overlayHint.text = hint;
    }

    public void HideOverlay() => overlay.SetActive(false);

    // ---- helpers ----
    Text MakeText(Transform parent, string s, int size, Color color, Vector2 anchor, Vector2 pos, Vector2 sizeDelta,
        FontStyle style = FontStyle.Normal, Vector2? pivot = null, TextAnchor align = TextAnchor.UpperLeft)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot ?? new Vector2(0, 1);
        rt.anchoredPosition = pos;
        rt.sizeDelta = sizeDelta;
        var t = go.GetComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.fontStyle = style;
        t.color = color;
        t.text = s;
        t.alignment = align;
        t.supportRichText = true;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        go.AddComponent<Shadow>().effectColor = new Color(0, 0, 0, 0.5f);
        return t;
    }

    void Panel(Transform parent, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
    {
        var go = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot ?? new Vector2(0, 1);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.color = new Color(0.03f, 0.05f, 0.14f, 0.7f);
        img.raycastTarget = false;
    }

    Image FullImage(Transform parent, string name, Color c)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        return img;
    }
}
