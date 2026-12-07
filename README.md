# Fruit images through a fruit fly's visual system

COSC 592 (Computer Vision) final project. Fruit photos (6 classes: fresh and
rotten apples, bananas, oranges) are shown to flyvis, a model of the fruit fly's
visual system built from its real wiring. We ask what the fly network picks up
about fruit, and how it compares to a small ordinary CNN.

## Setup on a new machine

Python 3.10 to 3.12 is needed (flyvis does not support 3.13).

```bash
python3.12 -m venv .venv
source .venv/bin/activate          # Windows: .venv\Scripts\activate
pip install -r requirements.txt
python get_data_light.py           # downloads one copy of the dataset (about 1.9 GB) into data/raw
jupyter lab
```

Then run the notebooks in order. Notebook 00 also downloads the pretrained fly
network (a few MB) into `data/flyvis`.

## Files

| File | What it does |
|---|---|
| `common.py` | Shared helpers used by every notebook |
| `get_data_light.py` | Downloads the fruit dataset |
| `00_setup_and_data.ipynb` | Checks the setup, counts images, makes the train / val / test split |
| `01_fly_eye_input.ipynb` | Turns photos into the fly's-eye view, shows neuron activity, measures speed |
| `02_baseline1_frozen_flyvis.ipynb` | Baseline 1: simple classifiers on the frozen fly network |
| `03_baseline2_small_cnn.ipynb` | Baseline 2: a tiny CNN matched in size to the fly model, plus a larger reference CNN |
| `04_proposed_finetune_flyvis.ipynb` | Proposed model: fine-tuning the fly network on fruit (six settings) |
| `06_results_and_qualitative.ipynb` | Final table, confusion matrices, error cases, Grad-CAM, t-SNE |
| `07_fly_security_guard.ipynb` | Fun extension: the frozen fly network watches CCTV clips and says fight or no fight |
| `unity/` | "Fly Guard", a small Unity game that plays back the fly guard's verdicts (see `unity/README.md`) |
| `poster/` | The research poster (PowerPoint and PDF) and the scripts that build it from the results |
| `checkpoints/` | Saved weights of the CNNs and the fly settings |
| `data/splits/` | The split used by every notebook (by original photo, so no photo is in two splits) |
| `results/` | Every number, as CSV |
| `figures/` | Every figure, as PNG |

## Status

- Done: notebooks 00, 01, 02, 03, 04, 06 (fruit study; final numbers in `results/final_table.csv`) and 07
  (security-guard extension; numbers in `results/07_guard_results.csv`).
- Not done: 05 (ResNet-18 reference), optional.
- The Unity game has not been opened in Unity yet.
- Notebook 06 has three "write here" cells (error cases, disagreements, Grad-CAM) for the author's own comments.

## Main result

The frozen fly network with a simple classifier beats chance by a wide margin. Fine-tuning the fly network
did not improve it in any setting, and a tiny CNN of similar size scores a few points higher.
See `results/final_table.csv` and `results/proposed_hparams.csv` for the numbers.

## Things to know before continuing

- The dataset repeats each of its 1,511 photos nine times in edited forms, and
  its own test folder reuses photos from its train folder. The split in
  `data/splits/` is by original photo instead. Notebook 00 has a switch
  (`USE_OFFICIAL_TEST_FOLDER`) to go back to the official folders.
- The fly network has 65 cell types and only 734 trainable numbers, so the CNN
  baseline should be very small for a fair comparison.
- All saved results come from runs on an RTX 4090. On a CPU the notebooks still run, but
  notebook 04 takes hours instead of minutes.
- Fine-tuning the fly network needs very small learning rates (about 1e-6) for its own parameters.
  The plan's rates (3e-4, 1e-4) made training unstable; notebook 04 shows that first attempt.
- `data/features/` (cached fly features and image arrays, about 2 GB) is not in git. Notebooks 02 to 04
  rebuild it when rerun.
- Notebook 07 needs the video dataset: `git clone https://github.com/seymanurakti/fight-detection-surv-dataset data/raw_video/fight-detection-surv-dataset`,
  and the `ffmpeg` program. RWF-2000 was considered first, but its authors have withdrawn the videos.
- Rules for the code: everything in notebooks, beginner-friendly, a comment on
  every line, seed 42, no hard-coded results, save every result to disk.
