# common.py
# Small helpers shared by all notebooks, so the same code is not copied around.
# Import this file BEFORE importing flyvis, because it tells flyvis where its data folder is.

import os  # for paths and environment variables
import random  # Python's own random numbers (needs a seed too)

# flyvis reads this setting when it is imported; keep its files inside the project folder
os.environ.setdefault("FLYVIS_ROOT_DIR", os.path.join("data", "flyvis"))

import numpy as np  # arrays
import torch  # tensors and neural networks
import torch.nn.functional as F  # padding function used for the sweep stimulus
from PIL import Image  # opens image files

# ---------------------------------------------------------------------------
# Windows fix for flyvis
# ---------------------------------------------------------------------------
# flyvis is only tested on Linux. On Windows its storage library (datamate) tries to
# delete a file that it still has open, which Windows forbids. We swap in a version of
# that one function that never keeps the file open. On Linux/Mac nothing is changed.
if os.name == "nt":  # "nt" means Windows
    import h5py  # the library that writes .h5 files
    import datamate.io  # the module that holds the original function
    import datamate.directory  # this module keeps its own reference to the function

    def _write_h5_windows(path, val):
        val = np.asarray(val)  # make sure we have an array
        path.parent.mkdir(parents=True, exist_ok=True)  # the folder must exist first
        if path.exists():
            path.unlink()  # remove an old file (it is closed, so Windows allows it)
        f = h5py.File(path, libver="latest", mode="w")  # create a fresh file
        f["data"] = val  # store the array under the name datamate expects
        f.swmr_mode = True  # same file mode as the original function
        f.close()  # close it so nothing stays locked

    datamate.io._write_h5 = _write_h5_windows  # replace the original
    datamate.directory._write_h5 = _write_h5_windows  # replace the second reference

import flyvis  # the fly visual system model (imported after the settings above)
import logging  # flyvis prints many status lines through Python's logging system

logging.getLogger().setLevel(logging.WARNING)  # only show warnings and errors, to keep notebooks readable
from flyvis.datasets.rendering import BoxEye  # flyvis's own image -> hex-grid renderer

# ---------------------------------------------------------------------------
# Settings used by every notebook
# ---------------------------------------------------------------------------
SEED = 42  # one seed everywhere so results repeat
DEVICE = flyvis.device  # "cuda" if a GPU exists, otherwise "cpu" (flyvis decides this)
DT = 1 / 50  # simulation time step in seconds (20 ms); the largest step flyvis accepts quietly
EYE_SIZE = 403  # image size fed to the eye: the eye spans 391 pixels, plus 6 spare pixels per side (see notebook 01)
N_FRAMES = 20  # default length of one stimulus (20 frames x 20 ms = 0.4 s)
N_GRAY = 5  # the flash stimulus starts with this many gray frames
PRETRAINED_NAME = "flow/0000/000"  # best-ranked model of the 50 pretrained flyvis models

# the 6 class folders, in a fixed order; the position in this list is the label 0..5
CLASS_NAMES = ["freshapples", "freshbanana", "freshoranges", "rottenapples", "rottenbanana", "rottenoranges"]


def seed_everything(seed=SEED):
    """Seed Python, NumPy and PyTorch so every run gives the same numbers."""
    random.seed(seed)  # Python's random module
    np.random.seed(seed)  # NumPy
    torch.manual_seed(seed)  # PyTorch on CPU
    if torch.cuda.is_available():
        torch.cuda.manual_seed_all(seed)  # PyTorch on GPU


# ---------------------------------------------------------------------------
# Images
# ---------------------------------------------------------------------------
def load_gray_image(path, size=EYE_SIZE):
    """Open an image file and return it as a gray (size x size) tensor with values 0..1."""
    image = Image.open(path)  # read the file
    image = image.convert("RGB")  # drop transparency so every file has the same format
    image = image.convert("L")  # "L" = grayscale; the motion pathway's photoreceptors ignore color
    image = image.resize((size, size))  # squash to the square the fly eye needs
    array = np.asarray(image, dtype=np.float32) / 255.0  # scale 0..255 to 0..1 (flyvis expects 0..1)
    return torch.from_numpy(array)  # shape (size, size)


def load_gray_batch(paths, size=EYE_SIZE):
    """Load several images and stack them into one tensor of shape (n_images, size, size)."""
    images = []  # collect the single images here
    for path in paths:
        images.append(load_gray_image(path, size))  # load one image at a time
    return torch.stack(images).to(DEVICE)  # one tensor, on the same device as the network


# ---------------------------------------------------------------------------
# Fly eye and stimuli
# ---------------------------------------------------------------------------
def make_eye():
    """Create the flyvis renderer that turns pixel images into 721 hexagonal 'eye pixels'."""
    return BoxEye(extent=15, kernel_size=13)  # the same eye settings the pretrained models used


def make_flash_stimulus(images, eye, n_frames=N_FRAMES, n_gray=N_GRAY):
    """Flash: a few gray frames, then the image held still.

    images: tensor (batch, height, width) with values 0..1.
    Returns a movie on the hex grid with shape (batch, n_frames, 1, 721).
    """
    hex_image = eye(images[:, None])  # add a frames axis and render: (batch, 1, 1, 721)
    gray = torch.full_like(hex_image, 0.5)  # a gray frame (0.5 = medium brightness)
    gray_part = gray.repeat(1, n_gray, 1, 1)  # repeat the gray frame n_gray times
    image_part = hex_image.repeat(1, n_frames - n_gray, 1, 1)  # hold the image for the rest
    return torch.cat([gray_part, image_part], dim=1)  # join along the time axis


def make_sweep_stimulus(images, eye, n_frames=N_FRAMES, shift_per_frame=4):
    """Sweep: the image slides to the right, so motion-sensitive cells have something to see.

    images: tensor (batch, height, width) with values 0..1.
    Returns a movie on the hex grid with shape (batch, n_frames, 1, 721).
    """
    width = images.shape[2]  # image width in pixels
    total = shift_per_frame * (n_frames - 1)  # how far the image travels in total (pixels)
    left = total // 2  # gray border added on the left
    right = total - left  # gray border added on the right
    padded = F.pad(images, (left, right), value=0.5)  # gray borders give the image room to move
    frames = []  # one shifted copy of the image per frame
    for t in range(n_frames):
        start = total - t * shift_per_frame  # the viewing window moves left, so the image moves right
        frames.append(padded[:, :, start:start + width])  # cut out what the eye sees at time t
    movie = torch.stack(frames, dim=1)  # shape (batch, n_frames, height, width)
    return eye(movie)  # render every frame onto the hex grid


# ---------------------------------------------------------------------------
# Fly network
# ---------------------------------------------------------------------------
def load_fly_network():
    """Load the pretrained flyvis network (the best of the 50-model ensemble)."""
    view = flyvis.NetworkView(flyvis.results_dir / PRETRAINED_NAME)  # points at the saved model
    network = view.init_network()  # builds the network and loads the trained weights
    return network


def get_cell_types(network):
    """Return the list of cell type names, in the order the network stores them."""
    names = network.connectome.unique_cell_types[:]  # stored as bytes
    return [str(name) for name in names.astype(str)]  # convert to normal Python strings


def get_cell_index(network, cell_type):
    """Return the positions of all neurons of one cell type inside the activity tensor."""
    return network.stimulus.layer_index[cell_type]  # flyvis keeps this lookup table


def run_fly_network(network, movie, dt=DT, train=False):
    """Run a hex-grid movie through the network.

    movie: tensor (batch, n_frames, 1, 721).
    train: True keeps gradients (needed for fine-tuning), False is faster and uses less memory.
    Returns the voltage of every neuron: tensor (batch, n_frames, n_neurons).
    """
    batch_size = movie.shape[0]  # number of movies
    n_frames = movie.shape[1]  # number of time steps
    # start every run from the resting state after 1 second of gray screen (no gradient needed)
    state = network.steady_state(1.0, dt, batch_size=1)
    network.stimulus.zero(batch_size, n_frames)  # clear flyvis's input buffer
    network.stimulus.add_input(movie)  # write the movie into the photoreceptors (R1-R8)
    with torch.set_grad_enabled(train):  # only track gradients when training
        activity = network(network.stimulus(), dt, state=state)  # simulate the network over time
    return activity


def pool_cell_types(activity, network, first_frame=0):
    """Summarise the activity as 2 numbers per cell type: mean and max across the eye.

    activity: tensor (batch, n_frames, n_neurons).
    first_frame: frames before this one are ignored (used to skip the gray frames of a flash).
    Returns tensor (batch, 2 * n_cell_types): first all the means, then all the maxes.
    """
    time_average = activity[:, first_frame:].mean(dim=1)  # average over time: (batch, n_neurons)
    means = []  # one column of means per cell type
    maxes = []  # one column of maxes per cell type
    for cell_type in get_cell_types(network):
        index = get_cell_index(network, cell_type)  # neurons that belong to this cell type
        cells = time_average[:, index]  # their activity: (batch, n_cells_of_this_type)
        means.append(cells.mean(dim=1))  # average over all positions in the eye
        maxes.append(cells.max(dim=1).values)  # strongest response anywhere in the eye
    return torch.cat([torch.stack(means, dim=1), torch.stack(maxes, dim=1)], dim=1)


def get_feature_names(network):
    """Names of the pooled features, in the same order pool_cell_types returns them."""
    cell_types = get_cell_types(network)  # e.g. ['R1', 'R2', ...]
    return [c + "_mean" for c in cell_types] + [c + "_max" for c in cell_types]


def get_fly_features(images, network, stimulus="flash", n_frames=N_FRAMES, eye=None, train=False):
    """Turn a batch of images into one feature vector per image using the fly network.

    images: tensor (batch, height, width), gray, values 0..1 (see load_gray_batch).
    stimulus: "flash" (gray, then the still image) or "sweep" (the image slides sideways).
    Returns tensor (batch, 2 * n_cell_types) = (batch, 130).

    Pooling rule (the same everywhere in the project): average each neuron over the frames
    in which the image is on screen, then take the mean and the max over each cell type.
    """
    if eye is None:
        eye = make_eye()  # build the renderer if the caller did not pass one
    if stimulus == "flash":
        movie = make_flash_stimulus(images, eye, n_frames)  # gray frames, then the image
        first_frame = N_GRAY  # skip the gray frames when pooling
    elif stimulus == "sweep":
        movie = make_sweep_stimulus(images, eye, n_frames)  # the sliding image
        first_frame = 0  # the image is on screen from the first frame
    else:
        raise ValueError("stimulus must be 'flash' or 'sweep'")  # catch typos early
    activity = run_fly_network(network, movie, DT, train)  # simulate the fly's visual system
    return pool_cell_types(activity, network, first_frame)  # 130 numbers per image


# ---------------------------------------------------------------------------
# Evaluation (the same metrics for every model)
# ---------------------------------------------------------------------------
def compute_metrics(true_labels, predicted_labels):
    """Return the project's three metrics as a dictionary.

    accuracy: share of images with the right class (6 classes).
    macro_f1: F1 score averaged over the 6 classes (used to pick models).
    fresh_rotten_accuracy: share of images where fresh vs. rotten is right, whatever the fruit.
    """
    from sklearn.metrics import accuracy_score, f1_score  # imported here so only notebooks that evaluate need sklearn

    true_labels = np.asarray(true_labels)  # make sure we have arrays
    predicted_labels = np.asarray(predicted_labels)  # same for the predictions
    true_rotten = true_labels >= 3  # labels 0-2 are fresh, labels 3-5 are rotten (see CLASS_NAMES)
    predicted_rotten = predicted_labels >= 3  # same mapping for the predictions
    return {
        "accuracy": accuracy_score(true_labels, predicted_labels),  # 6-class accuracy
        "macro_f1": f1_score(true_labels, predicted_labels, average="macro"),  # 6-class macro-F1
        "fresh_rotten_accuracy": float((true_rotten == predicted_rotten).mean()),  # 2-class accuracy
    }


# ---------------------------------------------------------------------------
# Plotting
# ---------------------------------------------------------------------------
def plot_hex(ax, values, cmap="gray", vmin=None, vmax=None):
    """Draw 721 values (one per hexagonal 'eye pixel') as a hexagon mosaic on a matplotlib axis."""
    centers = make_eye().receptor_centers.cpu().numpy()  # (721, 2): the pixel each eye-pixel looks at, as (row, column)
    x = centers[:, 1]  # column in the image = horizontal position
    y = -centers[:, 0]  # row in the image counts downwards, so flip it to draw the picture upright
    values = np.asarray(values).reshape(-1)  # make sure we have a flat array of 721 numbers
    width_in_points = ax.get_window_extent().width * 72 / ax.figure.dpi  # how wide this panel is on the page
    size = (1.15 * width_in_points / 33) ** 2  # hexagon size so that 31 hexagons (plus a margin) fill the panel
    points = ax.scatter(x, y, c=values, s=size, marker="H", cmap=cmap, vmin=vmin, vmax=vmax)  # one hexagon each
    ax.set_aspect("equal")  # keep hexagons from being stretched
    ax.set_facecolor("0.3")  # dark gray behind the eye, so white image areas stay visible
    ax.set_xticks([])  # no tick marks; it is a picture
    ax.set_yticks([])  # same for the vertical axis
    return points  # returned so the caller can add a colorbar


# ---------------------------------------------------------------------------
# Whole splits in memory (used by notebooks 03, 04 and 06)
# ---------------------------------------------------------------------------
def load_split_images(split, size):
    """Load every image of one split as gray (size x size) pictures.

    split: "train", "val" or "test" (the CSV files written by notebook 00).
    Opening 13,599 PNG files is slow, so the result is saved to data/features/ and reused next time.
    Returns (images, labels, paths): images is a uint8 array (n, size, size) with values 0..255.
    """
    import pandas as pd  # imported here so notebooks that never call this do not need pandas

    table = pd.read_csv(os.path.join("data", "splits", split + ".csv"))  # the list of images in this split
    cache_file = os.path.join("data", "features", "gray" + str(size) + "_" + split + ".npy")  # where the copy lives
    images = None  # will hold the array of images
    if os.path.exists(cache_file):
        images = np.load(cache_file)  # fast path: read the saved copy
        if len(images) != len(table):
            images = None  # the split changed since the copy was made, so rebuild it
    if images is None:
        images = np.zeros((len(table), size, size), dtype=np.uint8)  # one byte per pixel keeps memory small
        for i, path in enumerate(table["path"]):
            image = Image.open(path).convert("RGB").convert("L")  # same gray conversion as load_gray_image
            images[i] = np.asarray(image.resize((size, size)))  # resize and store
        os.makedirs(os.path.dirname(cache_file), exist_ok=True)  # make sure the folder exists
        np.save(cache_file, images)  # save the copy for next time
    return images, table["label"].to_numpy(), table["path"].tolist()


# ---------------------------------------------------------------------------
# Small CNN (baseline 2; built here so notebooks 03 and 06 create exactly the same model)
# ---------------------------------------------------------------------------
def make_cnn(c1, c2, c3, in_channels=1, n_classes=len(CLASS_NAMES)):
    """A tiny CNN for 64 x 64 images: 3 conv layers, then one linear layer.

    c1, c2, c3: number of filters in the three conv layers (this sets the model size).
    in_channels: 1 for a gray image (fruit notebooks), 2 for the video notebook (picture + motion).
    n_classes: number of output scores (6 fruit classes by default).
    Layer positions matter for notebook 06: [7] is the last conv output, [:10] gives the feature vector.
    """
    nn = torch.nn  # short name for the layers module
    return nn.Sequential(
        nn.Conv2d(in_channels, c1, kernel_size=3, padding=1),  # [0] input channels in, c1 feature maps out (64 x 64)
        nn.ReLU(),  # [1] keep positive responses only
        nn.MaxPool2d(2),  # [2] halve the size: 64 -> 32
        nn.Conv2d(c1, c2, kernel_size=3, padding=1),  # [3] second conv layer (32 x 32)
        nn.ReLU(),  # [4]
        nn.MaxPool2d(2),  # [5] halve again: 32 -> 16
        nn.Conv2d(c2, c3, kernel_size=3, padding=1),  # [6] third conv layer (16 x 16)
        nn.ReLU(),  # [7] the last feature maps (Grad-CAM looks at these)
        nn.AdaptiveAvgPool2d(1),  # [8] average each feature map over the whole image
        nn.Flatten(),  # [9] turn (batch, c3, 1, 1) into (batch, c3): the feature vector
        nn.Linear(c3, n_classes),  # [10] one score per class
    )


def count_trainable(parameters):
    """Count how many single numbers are in a list of trainable tensors."""
    return int(sum(p.numel() for p in parameters if p.requires_grad))


def plot_confusion(ax, true_labels, predicted_labels, title):
    """Draw a 6 x 6 confusion matrix (rows = true class, columns = predicted class) on a matplotlib axis."""
    from sklearn.metrics import confusion_matrix  # counts how often each true class got each prediction

    matrix = confusion_matrix(true_labels, predicted_labels, labels=list(range(len(CLASS_NAMES))))  # 6 x 6 counts
    ax.imshow(matrix, cmap="Blues")  # darker blue = more images
    for row in range(matrix.shape[0]):
        for col in range(matrix.shape[1]):
            color = "white" if matrix[row, col] > matrix.max() / 2 else "black"  # readable on dark and light cells
            ax.text(col, row, str(matrix[row, col]), ha="center", va="center", color=color, fontsize=8)  # the count
    ax.set_xticks(range(len(CLASS_NAMES)))  # one tick per class
    ax.set_xticklabels(CLASS_NAMES, rotation=45, ha="right", fontsize=8)  # class names along the bottom
    ax.set_yticks(range(len(CLASS_NAMES)))  # one tick per class
    ax.set_yticklabels(CLASS_NAMES, fontsize=8)  # class names along the side
    ax.set_xlabel("predicted")  # columns
    ax.set_ylabel("true")  # rows
    ax.set_title(title, fontsize=10)  # which model this is
