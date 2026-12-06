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
| `data/splits/` | The split used by every notebook (by original photo, so no photo is in two splits) |
| `results/` | Every number, as CSV |
| `figures/` | Every figure, as PNG |

## Status

- Done: notebooks 00, 01, 02.
- Next: 03 (small CNN baseline), 04 (fine-tune the fly network, at least four
  settings), 06 (final table and figures). 05 (ResNet-18 reference) and 07 are optional.

## Things to know before continuing

- The dataset repeats each of its 1,511 photos nine times in edited forms, and
  its own test folder reuses photos from its train folder. The split in
  `data/splits/` is by original photo instead. Notebook 00 has a switch
  (`USE_OFFICIAL_TEST_FOLDER`) to go back to the official folders.
- The fly network has 65 cell types and only 734 trainable numbers, so the CNN
  baseline should be very small for a fair comparison.
- Timings in `results/01_timing.csv` were measured on a laptop CPU. On a GPU,
  rerun notebook 01 to get new timings before planning notebook 04.
- `data/features/` (cached fly features) is not in git. Notebook 02 rebuilds it
  when rerun.
- Rules for the code: everything in notebooks, beginner-friendly, a comment on
  every line, seed 42, no hard-coded results, save every result to disk.
