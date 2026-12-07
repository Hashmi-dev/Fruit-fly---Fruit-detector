// Builds the research poster (36 x 48 inches, portrait) as an editable PowerPoint file.
// Every number comes from poster_data.json, which make_data.py fills from the results/ CSV files.
const pptxgen = require("pptxgenjs");
const fs = require("fs");
const path = require("path");

const [, , dataFile, figDir, outFile] = process.argv;
const D = JSON.parse(fs.readFileSync(dataFile, "utf8"));

// ---------- helpers for numbers ----------
const pct = (x) => (x * 100).toFixed(1) + "%";
const f2 = (x) => x.toFixed(2);
const num = (x) => Math.round(x).toLocaleString("en-US");

// ---------- look ----------
const GREEN = "046A38", INK = "1A1A1A", MUTED = "4A4A4A", PAGE = "E3EEE6", WHITE = "FFFFFF";
const BLUE = "AECDE8", GRAY = "E3E3E3", ORANGE = "F7C9A0", LEAF = "B9DFB0";
const HEAD = "Cambria", BODY = "Calibri";
const BODY_PT = 30, HEAD_PT = 46, CAP_PT = 22;

const pres = new pptxgen();
pres.defineLayout({ name: "POSTER", width: 36, height: 48 });
pres.layout = "POSTER";
pres.theme = { headFontFace: HEAD, bodyFontFace: BODY };
pres.title = "Fruit Through a Fruit Fly's Eyes";
const s = pres.addSlide();
s.background = { color: PAGE };

// turn "plain **bold** plain" into text runs; bold parts are green like on the earlier poster
function runs(text, opts = {}) {
  const out = [];
  text.split("**").forEach((p, i) => {
    if (p !== "") out.push({ text: p, options: i % 2 === 1 ? { bold: true, color: GREEN, ...opts } : { ...opts } });
  });
  return out;
}
function paragraphs(items) {
  const out = [];
  items.forEach((it, k) => {
    const isBullet = typeof it !== "string";
    const r = runs(isBullet ? it.b : it);
    if (isBullet) r[0].options = { ...r[0].options, bullet: { indent: 28 } };
    r[r.length - 1].options = { ...r[r.length - 1].options, breakLine: k < items.length - 1 };
    out.push(...r);
  });
  return out;
}
// estimate how tall a block of text will be, so blocks can be stacked without gaps or overlaps
const PARA_GAP_PT = 10;
function estimate(items, w, size) {
  const charW = size * 0.41 / 72, lineH = size * 1.2 / 72;
  let h = 0;
  items.forEach((it) => {
    const isBullet = typeof it !== "string";
    const text = (isBullet ? it.b : it).replace(/\*\*/g, "");
    const perLine = Math.floor((w - (isBullet ? 0.4 : 0)) / charW);
    h += Math.ceil(text.length / perLine) * lineH + PARA_GAP_PT / 72;
  });
  return h;
}
function panel(x, y, w, h, name) {
  s.addShape(pres.ShapeType.rect, { x, y, w, h, fill: { color: WHITE }, line: { color: GREEN, width: 2.25 }, objectName: name });
}
function heading(text, x, y, w) {
  s.addText(text, { x, y, w, h: 1.0, fontFace: BODY, fontSize: HEAD_PT, bold: true, color: GREEN, align: "center", valign: "middle", margin: 0, isTextBox: true });
  return y + 1.15;
}
// add a text block and return the y position just below it
function body(items, x, y, w, size = BODY_PT) {
  const h = estimate(items, w, size);
  s.addText(paragraphs(items), { x, y, w, h, fontFace: BODY, fontSize: size, color: INK, align: "left", valign: "top", margin: 0, paraSpaceAfter: PARA_GAP_PT, isTextBox: true });
  return y + h + 0.15;
}
function caption(text, x, y, w) {
  s.addText(runs(text), { x, y, w, h: 0.5, fontFace: BODY, fontSize: CAP_PT, color: MUTED, align: "center", valign: "top", margin: 0, isTextBox: true });
  return y + 0.75;
}
function table(rows, x, y, w, colW, size = 25, rowH = 0.6) {
  const cells = rows.map((r, ri) => r.map((c, ci) => ({
    text: String(c),
    options: { bold: ri === 0, color: ri === 0 ? WHITE : INK, fill: { color: ri === 0 ? GREEN : (ri % 2 === 0 ? "F1F6F2" : WHITE) }, align: ci === 0 ? "left" : "center", valign: "middle", fontFace: BODY, fontSize: size },
  })));
  s.addTable(cells, { x, y, w, colW, rowH, border: { type: "solid", color: "B7C9BC", pt: 1 }, margin: [0.03, 0.12, 0.03, 0.12] });
  return y + rows.length * rowH + 0.12;
}

// ---------- geometry ----------
const M = 0.7, GAP = 0.5, PAD = 0.4;
const CW = (36 - 2 * M - 2 * GAP) / 3;
const X = [M, M + CW + GAP, M + 2 * (CW + GAP)];
const IW = CW - 2 * PAD;
const R1Y = 5.9, R1H = 13.5, BANDY = R1Y + R1H + 0.4, BANDH = 10.3, R2Y = BANDY + BANDH + 0.4, R2H = 46.6 - R2Y;
const R1B = R1Y + R1H, R2B = R2Y + R2H;

// ---------- header ----------
s.addShape(pres.ShapeType.rect, { x: 0, y: 0, w: 36, h: 5.4, fill: { color: WHITE }, line: { color: WHITE, width: 0 } });
s.addText("Fruit Through a Fruit Fly's Eyes: Can a Motion-Vision Network Tell Fresh Fruit from Rotten?", {
  x: 2.2, y: 0.45, w: 31.6, h: 3.0, fontFace: HEAD, fontSize: 80, bold: true, color: GREEN, align: "center", valign: "middle", margin: 0, isTextBox: true,
});
s.addText("Ahmad Hashmi", { x: 2.2, y: 3.5, w: 31.6, h: 0.8, fontFace: BODY, fontSize: 42, color: INK, align: "center", valign: "middle", margin: 0, isTextBox: true });
s.addText("Eastern Michigan University  |  COSC 592 Computer Vision", { x: 2.2, y: 4.3, w: 31.6, h: 0.75, fontFace: BODY, fontSize: 36, color: MUTED, align: "center", valign: "middle", margin: 0, isTextBox: true });

// ---------- row 1, column 1: introduction + questions ----------
panel(X[0], R1Y, CW, R1H, "Panel intro");
let y = heading("Introduction", X[0], R1Y + 0.25, CW);
y = body([
  "Fruit flies eat and lay eggs in ripe and rotting fruit. Their brain is one of the few whose **wiring has been mapped** neuron by neuron.",
  "**flyvis** (Lappalainen et al., 2024) turns that wiring map into a working computer model of the fly's visual system. It was trained to detect **motion** and has never seen fruit.",
  "We show it ordinary fruit photos and ask how much it can tell about them, and how it compares to a standard neural network of the same size.",
], X[0] + PAD, y, IW);
y = heading("Research Questions", X[0], y + 0.25, CW);
y = body([
  "**Q1. Without training on fruit:** can a simple classifier read the fruit type, and fresh versus rotten, from the fly model's neural activity?",
  "**Q2. After training on fruit:** does the fly model improve, and how does it compare with a small ordinary network (CNN)?",
  "Real flies find fruit mostly by **smell**. This study only tests what a model of their motion vision can separate.",
], X[0] + PAD, y, IW);

// ---------- row 1, column 2: dataset ----------
panel(X[1], R1Y, CW, R1H, "Panel dataset");
y = heading("Dataset", X[1], R1Y + 0.25, CW);
const C = Object.fromEntries(D.counts.map((r) => [r.class_name, r.train + r.test]));
const total = C["TOTAL"];
const S = D.splits.reduce((a, r) => ({ train: a.train + r.train, val: a.val + r.val, test: a.test + r.test }), { train: 0, val: 0, test: 0 });
y = body([`Kaggle \"Fruits fresh and rotten for classification\": **${num(total)} images** in six classes.`], X[1] + PAD, y, IW);
y = table([
  ["", "Apples", "Bananas", "Oranges"],
  ["Fresh", num(C.freshapples), num(C.freshbanana), num(C.freshoranges)],
  ["Rotten", num(C.rottenapples), num(C.rottenbanana), num(C.rottenoranges)],
], X[1] + PAD, y, IW, [IW * 0.25, IW * 0.25, IW * 0.25, IW * 0.25]);
y = caption("**Table 1.** Images per class.", X[1] + PAD, y, IW);
y = heading("A Leak in the Official Split", X[1], y, CW);
y = body([
  `The ${num(total)} images are only **${num(total / 9)} photos**. Each appears 9 times: the original plus rotated, flipped, noisy and shifted copies.`,
  "The dataset's own test folder reuses the photos of its train folder, so a model could score well by **remembering photos**.",
  "We split by **original photo** instead.",
], X[1] + PAD, y, IW);
y = table([
  ["Split", "Images", "Used for"],
  ["Train", num(S.train), "Fitting models"],
  ["Validation", num(S.val), "Choosing settings"],
  ["Test", num(S.test), "Final scores only"],
], X[1] + PAD, y + 0.1, IW, [IW * 0.28, IW * 0.24, IW * 0.48]);
caption("**Table 2.** Our split by original photo.", X[1] + PAD, y, IW);

// ---------- row 1, column 3: how the fly sees fruit ----------
panel(X[2], R1Y, CW, R1H, "Panel fly eye");
y = heading("How the Fly Sees Fruit", X[2], R1Y + 0.25, CW);
const eyeH = IW * 1573 / 3024;
s.addImage({ path: path.join(figDir, "01_fly_eye_view.png"), x: X[2] + PAD, y, w: IW, h: eyeH, altText: "Six fruit photos in color, in gray, and as seen through the fly model's 721 hexagonal eye-pixels" });
y = caption("**Figure 1.** Photo, gray version, and the fly's-eye view (721 hexagonal eye-pixels).", X[2] + PAD, y + eyeH + 0.1, IW);
body([
  "A fly's eye is a **honeycomb of lenses**. Each sees one blurry patch, so fine texture such as rot spots mostly disappears.",
  { b: "The photo is turned **gray**: the cells feeding motion vision do not see color." },
  { b: "The still image becomes a short **movie** (0.4 s): it flashes on, or slides sideways." },
  { b: "The model simulates its neurons over time. We keep **130 numbers** per image: the average and the strongest response of each of 65 cell types." },
], X[2] + PAD, y, IW);

// ---------- full-width band: the three models ----------
panel(M, BANDY, 36 - 2 * M, BANDH, "Panel models");
heading("Three Models, One Set of Test Photos", M, BANDY + 0.2, 36 - 2 * M);
const P = Object.fromEntries(D.params.map((r) => [r.model, r.trainable_parameters]));
const tinyN = P["tiny CNN (baseline 2)"], largeN = P["larger CNN (reference)"], headN = P["fly: head only"];
const flyN = D.hparams.find((h) => h.config === "C").trainable_parameters - headN; // connection strengths + speeds unlocked in setting C
function modelRow(yTop, label, sub, boxes) {
  const lx = M + 0.35, lw = 5.6, bx0 = lx + lw + 0.3, bw = 36 - M - 0.35 - bx0;
  s.addText([{ text: label, options: { bold: true, color: GREEN, fontSize: 32, breakLine: true } }, { text: sub, options: { color: INK, fontSize: 22 } }],
    { x: lx, y: yTop - 0.1, w: lw, h: 2.5, fontFace: BODY, align: "left", valign: "middle", margin: 0, isTextBox: true });
  const n = boxes.length, gap = 0.34, w = (bw - gap * (n - 1)) / n;
  boxes.forEach((b, i) => {
    const x = bx0 + i * (w + gap);
    s.addText(b.t, { shape: pres.ShapeType.roundRect, rectRadius: 0.08, x, y: yTop, w, h: 1.8, fill: { color: b.c }, line: { color: INK, width: 1.25 }, fontFace: BODY, fontSize: 23, color: INK, align: "center", valign: "middle", margin: 0.04 });
    if (b.s) s.addText(b.s, { x: x - 0.17, y: yTop + 1.85, w: w + 0.34, h: 0.5, fontFace: BODY, fontSize: 20, italic: true, color: MUTED, align: "center", valign: "top", margin: 0, isTextBox: true });
    if (i < n - 1) s.addShape(pres.ShapeType.line, { x: x + w + 0.03, y: yTop + 0.9, w: gap - 0.06, h: 0, line: { color: INK, width: 2, endArrowType: "triangle" } });
  });
}
const cnnBoxes = (c1, c2, c3) => {
  const k = (i, o) => num(i * o * 9 + o) + " numbers";
  return [
    { t: "Input\ngray image\n64 x 64", c: WHITE },
    { t: `Conv 3x3\n+ ReLU\n${c1} filters`, c: BLUE, s: k(1, c1) },
    { t: "Max pool\n32 x 32", c: GRAY },
    { t: `Conv 3x3\n+ ReLU\n${c2} filters`, c: BLUE, s: k(c1, c2) },
    { t: "Max pool\n16 x 16", c: GRAY },
    { t: `Conv 3x3\n+ ReLU\n${c3} filters`, c: BLUE, s: k(c2, c3) },
    { t: `Average\nover image\n${c3} numbers`, c: GRAY },
    { t: `Linear layer\n${c3} -> 6`, c: ORANGE, s: num(c3 * 6 + 6) + " numbers" },
    { t: "Output\n6 class\nscores", c: WHITE },
  ];
};
modelRow(BANDY + 1.5, "Fly model (flyvis)", `Wiring copied from a real fly. Pretrained on motion, never on fruit. Up to ${num(flyN)} of its numbers unlocked for training, plus ${num(headN)} in the classifier.`, [
  { t: "Input\ngray image\n403 x 403", c: WHITE },
  { t: "Fly eye\n721 hexagonal\neye-pixels", c: GRAY },
  { t: "Movie\n20 frames\nflash or sweep", c: GRAY },
  { t: "flyvis network\n45,669 neurons\n65 cell types", c: LEAF, s: "pretrained on motion" },
  { t: "Pool per cell type\nmean and max\n130 numbers", c: GRAY },
  { t: "Linear layer\n130 -> 6", c: ORANGE, s: num(headN) + " numbers" },
  { t: "Output\n6 class scores", c: WHITE },
]);
modelRow(BANDY + 4.4, "Tiny CNN", `Not pretrained: starts from random numbers and learns only from our training photos. ${num(tinyN)} trainable numbers, matched to the fly model.`, cnnBoxes(6, 10, 10));
modelRow(BANDY + 7.3, "Larger CNN (reference)", `Not pretrained. Same layout with more filters. ${num(largeN)} trainable numbers.`, cnnBoxes(16, 32, 64));
s.addText(runs("**Figure 2.** The three models. Colored boxes hold trainable numbers; gray boxes have nothing to learn. All models see gray images and are scored on the same test photos."),
  { x: M + 0.35, y: BANDY + BANDH - 0.6, w: 36 - 2 * M - 0.7, h: 0.5, fontFace: BODY, fontSize: CAP_PT, color: MUTED, align: "center", valign: "middle", margin: 0, isTextBox: true });

// shared chart text sizes
const AX = 20, CHART_FONT = "+mn-lt";

// ---------- row 2, column 1: results ----------
panel(X[0], R2Y, CW, R2H, "Panel results");
y = heading("Results", X[0], R2Y + 0.25, CW);
const rr = (name, r) => [name, pct(r.test_accuracy), f2(r.test_macro_f1), pct(r.test_fresh_rotten_accuracy)];
y = table([
  ["Model", "Accuracy", "Macro-F1", "Fresh / rotten"],
  rr("Always guess the largest class", D.chance),
  rr("Fly light sensors only", D.photo),
  rr("Fly model, not trained on fruit", D.frozen),
  rr("Fly model, trained on fruit", D.proposed),
  rr("Tiny CNN", D.tiny),
  rr("Larger CNN (reference)", D.larger),
], X[0] + PAD, y, IW, [IW * 0.46, IW * 0.17, IW * 0.16, IW * 0.21], 23, 0.58);
y = caption(`**Table 3.** Scores on the ${num(S.test)} test photos.`, X[0] + PAD, y, IW);
const gapCnn = (D.tiny.test_accuracy - D.frozen.test_accuracy) * 100;
y = body([
  `**Q1: yes.** Never trained on fruit, the fly model names the right class for **${pct(D.frozen.test_accuracy)}** of test photos and gets fresh versus rotten right **${pct(D.frozen.test_fresh_rotten_accuracy)}** of the time. Guessing gives ${pct(D.chance.test_accuracy)}.`,
  `**The wiring adds a lot.** The light sensors alone reach ${pct(D.photo.test_accuracy)}. The rest of the network adds about ${Math.round((D.frozen.test_accuracy - D.photo.test_accuracy) * 100)} points.`,
  `**Q2: the tiny CNN is ahead by ${gapCnn.toFixed(1)} points**, and training the fly model on fruit did not improve it (next panel).`,
], X[0] + PAD, y, IW);
const labels = ["Fresh apple", "Fresh banana", "Fresh orange", "Rotten apple", "Rotten banana", "Rotten orange"];
const series = [["Fly model, not trained on fruit", "frozen fly + logistic regression", "8A8A8A"], ["Tiny CNN", "tiny CNN", "2E75B6"]];
let chartH = R2B - y - 1.0;
s.addChart(pres.charts.BAR, series.map(([n, key]) => ({ name: n, labels, values: D.recall[key].map((v) => Math.round(v * 100)) })), {
  x: X[0] + PAD, y, w: IW, h: chartH, barDir: "col", barGrouping: "clustered", barGapWidthPct: 55, chartColors: series.map((x) => x[2]),
  showLegend: true, legendPos: "t", legendFontSize: AX, legendFontFace: CHART_FONT, showValue: true, dataLabelPosition: "outEnd", dataLabelFontSize: 18, dataLabelFontFace: CHART_FONT, dataLabelColor: INK,
  catAxisLabelFontSize: 17, catAxisLabelFontFace: CHART_FONT, catAxisLabelColor: INK, valAxisLabelFontSize: AX, valAxisLabelFontFace: CHART_FONT, valAxisLabelColor: INK,
  valAxisMinVal: 0, valAxisMaxVal: 100, valAxisMajorUnit: 25, valGridLine: { color: "D9D9D9", size: 0.75 }, catGridLine: { style: "none" },
  showValAxisTitle: true, valAxisTitle: "% of test photos recognized", valAxisTitleFontSize: AX, valAxisTitleFontFace: CHART_FONT, valAxisTitleColor: INK,
});
caption("**Figure 3.** Bananas are easy for both models. Rotten oranges are hardest.", X[0] + PAD, y + chartH + 0.15, IW);

// ---------- row 2, column 2: training the fly network ----------
panel(X[1], R2Y, CW, R2H, "Panel finetune");
y = heading("Training the Fly Model on Fruit", X[1], R2Y + 0.25, CW);
const lo = Math.min(...D.first_after1), hi = Math.max(...D.first_after1);
const nFine = D.hparams.filter((h) => h.config !== "A").length;
const nBeat = D.hparams.filter((h) => h.config !== "A" && h.best_epoch > 0).length;
y = body([
  "The wiring stays fixed. Only numbers that already exist may change: **connection strengths** (604) and, in one setting, how fast each cell type reacts (65).",
  `**First attempt: it broke.** With ordinary learning rates, the validation score fell from ${f2(D.first_B[0])} to between ${f2(lo)} and ${f2(hi)} after one pass over the data.`,
  `**Second attempt: stable, no gain.** With rates about 100 times smaller, training was stable, but **${nBeat} of ${nFine} settings** beat their starting point.`,
], X[1] + PAD, y, IW);
const tail = [
  "**Why so fragile?** Connection strengths are tiny numbers, and the network feeds its output back into itself, so small changes grow. (Our explanation, not tested separately.)",
  "**What limits the score?** Likely our readout. The 130 numbers say how active each cell type is, but not **where** in the eye, so shape is lost.",
];
const tailH = estimate(tail, IW, BODY_PT);
chartH = R2B - y - tailH - 1.35;
const ep = [0, 1, 2, 3, 4, 5, 6].map(String);
s.addChart(pres.charts.LINE, [
  { name: "Ordinary learning rate", labels: ep, values: ep.map((_, i) => (i < D.first_B.length ? +D.first_B[i].toFixed(3) : null)) },
  { name: "100x smaller learning rate", labels: ep, values: ep.map((_, i) => (i < D.second_B.length ? +D.second_B[i].toFixed(3) : null)) },
], {
  x: X[1] + PAD, y, w: IW, h: chartH, chartColors: ["C0392B", GREEN], lineSize: 5, lineDataSymbolSize: 12,
  showLegend: true, legendPos: "t", legendFontSize: AX, legendFontFace: CHART_FONT,
  catAxisLabelFontSize: AX, catAxisLabelFontFace: CHART_FONT, catAxisLabelColor: INK, valAxisLabelFontSize: AX, valAxisLabelFontFace: CHART_FONT, valAxisLabelColor: INK,
  valAxisMinVal: 0, valAxisMaxVal: 0.8, valAxisMajorUnit: 0.2, valGridLine: { color: "D9D9D9", size: 0.75 }, catGridLine: { style: "none" },
  showCatAxisTitle: true, catAxisTitle: "Passes over the training photos (0 = before training)", catAxisTitleFontSize: AX, catAxisTitleFontFace: CHART_FONT, catAxisTitleColor: INK,
  showValAxisTitle: true, valAxisTitle: "Validation macro-F1", valAxisTitleFontSize: AX, valAxisTitleFontFace: CHART_FONT, valAxisTitleColor: INK,
});
y = caption("**Figure 4.** Training the connection strengths. Neither run ends above its start.", X[1] + PAD, y + chartH + 0.15, IW);
body(tail, X[1] + PAD, y, IW);

// ---------- row 2, column 3: fairness + takeaway ----------
panel(X[2], R2Y, CW, R2H, "Panel fairness");
y = heading("How Fair Is the Comparison?", X[2], R2Y + 0.25, CW);
y = body([
  "**Kept equal:** same photos and split, no test photo seen in training, gray images for all, similar number of trainable numbers. **No model was pretrained on this dataset.**",
  "**Things that favor the CNN:**",
  { b: "**Sharper input:** 4,096 pixels against the fly's 721." },
  { b: "**Purpose:** all its numbers are tuned for fruit. The fly model is tuned for motion." },
  { b: "**Freedom:** it can learn any filter. The fly model must keep its wiring." },
  { b: "**Shortcuts:** it sometimes looks at image corners left black by the dataset's rotated copies." },
  "**In the fly model's favor:** it arrives already trained, though on another task.",
], X[2] + PAD, y, IW);
y = heading("Takeaway and Next Steps", X[2], y + 0.25, CW);
const ag = D.agree.find((a) => a.model_2 === "tiny CNN");
body([
  `A network wired like a fly's motion vision, **never trained on fruit**, separates fresh and rotten fruit far better than chance. A tiny CNN built for the task is only **${gapCnn.toFixed(1)} points** ahead, despite its advantages.`,
  `The models fail differently: the fly model gets **${num(ag.only_model_1_right)}** test photos right that the CNN gets wrong.`,
  "This does not rank a fly's brain against a CNN: fly vision is built for motion and flight, not for labeling still pictures.",
  "**Next:** a readout that keeps position in the eye, gentler training, and repeated runs to see which gaps are real.",
], X[2] + PAD, y, IW);

// ---------- footer ----------
s.addText([{ text: "Code: ", options: { bold: true } }, { text: "github.com/Hashmi-dev/Fruit-fly---Fruit-detector", options: { bold: true, hyperlink: { url: "https://github.com/Hashmi-dev/Fruit-fly---Fruit-detector" } } }],
  { x: M, y: 46.85, w: 16, h: 0.6, fontFace: BODY, fontSize: 24, color: GREEN, align: "left", valign: "middle", margin: 0, isTextBox: true });
s.addText("Fly model: Lappalainen et al., Nature 2024 (flyvis). Data: Kaggle, Fruits fresh and rotten for classification.",
  { x: 16.7, y: 46.85, w: 36 - M - 16.7, h: 0.6, fontFace: BODY, fontSize: 22, bold: true, color: GREEN, align: "right", valign: "middle", margin: 0, isTextBox: true });

pres.writeFile({ fileName: outFile }).then(() => console.log("wrote", outFile));
