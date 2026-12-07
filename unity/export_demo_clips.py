# export_demo_clips.py
# Prepares the data for the Unity game "Fly Guard".
#
# Run it from the project folder, after notebook 07 has been run:
#     python unity/export_demo_clips.py
#
# For a handful of security-camera clips it writes, into unity/FlyGuard/Assets/StreamingAssets/FlyGuardDemo/:
#   <clip>/cam_000.jpg ...   what the camera filmed (25 pictures per second)
#   <clip>/eye_000.jpg ...   the same moments as the fly's eye sees them (721 hexagonal eye-pixels)
#   <clip>/verdict.json      the fly guard's fight probability, the true answer, and a motion-cell trace
#   manifest.json            the list of clips
#
# The fight probability of each clip comes from notebook 07's cross-validation: it was produced by a
# guard that never saw any clip from the same source video. So the game shows the guard's honest
# performance, mistakes included. Clips are picked at random (fixed seed), not by hand.

import json  # writing the small text files Unity reads
import os  # folders and paths
import subprocess  # runs ffmpeg
import sys  # to find the project folder

sys.path.insert(0, os.getcwd())  # so "import common" works when run from the project folder
import common  # the project's helpers (loads flyvis)
import numpy as np  # arrays
import pandas as pd  # tables
import torch  # tensors
from PIL import Image  # saving pictures

N_FIGHT = 6  # how many fight clips go into the game
N_CALM = 6  # how many calm clips go into the game
GUARD = "fly network, motion summary"  # which guard from notebook 07 is the fly in the game
OUT_DIR = os.path.join("unity", "FlyGuard", "Assets", "StreamingAssets", "FlyGuardDemo")  # where the game reads its data
GAME_FPS = 25  # pictures per second shown in the game
FLY_FPS = 50  # pictures per second the fly network watches (20 ms steps)
N_FLY_FRAMES = 100  # 2 seconds
EYE_PICTURE = 240  # side length of the fly's-eye pictures in pixels
MOTION_CELLS = ["T4a", "T4b", "T4c", "T4d", "T5a", "T5b", "T5c", "T5d"]  # the fly's motion detectors

common.seed_everything(42)  # same clips on every run
clips = pd.read_csv("data/splits/07_clips.csv")  # the clip list from notebook 07
predictions = pd.read_csv("results/07_guard_predictions.csv")  # out-of-fold fight probabilities from notebook 07
results = pd.read_csv("results/07_guard_results.csv")  # overall scores of each guard
assert list(clips["clip"]) == list(predictions["clip"]), "clip list and predictions do not match"
clips["probability"] = predictions[GUARD]  # the fly guard's probability for every clip
guard_accuracy = float(results[results["guard"] == GUARD]["accuracy"].iloc[0])  # its overall accuracy

fights = clips[clips["label"] == 1].sample(n=N_FIGHT, random_state=42)  # random fight clips
calm = clips[clips["label"] == 0].sample(n=N_CALM, random_state=42)  # random calm clips
chosen = pd.concat([fights, calm]).sample(frac=1, random_state=42)  # mix the order

network = common.load_fly_network()  # the pretrained fly network
eye = common.make_eye()  # pixels -> 721 eye-pixels
motion_index = np.concatenate([np.asarray(common.get_cell_index(network, c)) for c in MOTION_CELLS])  # all T4 and T5 cells

# a lookup picture for drawing the fly's eye quickly: for every pixel, which eye-pixel is closest
centers = eye.receptor_centers.cpu().numpy() + common.EYE_SIZE / 2  # (721, 2) as (row, column); flyvis counts from the image centre, so shift to the corner
scale = EYE_PICTURE / common.EYE_SIZE  # shrink factor from 403 to the picture size
rows, columns = np.mgrid[0:EYE_PICTURE, 0:EYE_PICTURE]  # coordinates of every pixel in the small picture
distance = (rows[..., None] / scale - centers[:, 0]) ** 2 + (columns[..., None] / scale - centers[:, 1]) ** 2  # to every eye-pixel
nearest = distance.argmin(axis=2)  # the closest eye-pixel for each pixel
outside = np.sqrt(distance.min(axis=2)) > 9.0  # pixels that are not close to any eye-pixel (outside the eye)


def read_gray(path):
    """Read a clip as 100 gray frames of 403 x 403 pixels (what the fly network watches)."""
    command = ["ffmpeg", "-v", "error", "-i", path, "-vf",
               "fps=" + str(FLY_FPS) + ",scale=" + str(common.EYE_SIZE) + ":" + str(common.EYE_SIZE) + ",format=gray",
               "-frames:v", str(N_FLY_FRAMES), "-f", "rawvideo", "-"]  # same settings as notebook 07
    raw = subprocess.run(command, capture_output=True, check=True).stdout  # run ffmpeg
    frames = np.frombuffer(raw, dtype=np.uint8).reshape(-1, common.EYE_SIZE, common.EYE_SIZE)  # one picture per frame
    if len(frames) < N_FLY_FRAMES:
        frames = np.concatenate([frames, np.repeat(frames[-1:], N_FLY_FRAMES - len(frames), axis=0)])  # pad short clips
    return frames


os.makedirs(OUT_DIR, exist_ok=True)  # make the output folder
traces = {}  # clip name -> motion-cell trace, before scaling
for _, row in chosen.iterrows():
    clip_dir = os.path.join(OUT_DIR, row["clip"])  # folder of this clip
    os.makedirs(clip_dir, exist_ok=True)  # create it
    for old in os.listdir(clip_dir):
        os.remove(os.path.join(clip_dir, old))  # start clean if the script is run again
    # 1) the camera pictures, in color, straight from the video file
    subprocess.run(["ffmpeg", "-v", "error", "-y", "-i", row["path"], "-vf", "fps=" + str(GAME_FPS) + ",scale=480:360",
                    "-frames:v", str(N_FLY_FRAMES // 2), "-q:v", "4", os.path.join(clip_dir, "cam_%03d.jpg")], check=True)  # 50 pictures
    # ffmpeg numbers pictures from 1; rename them so they start at 000
    for i, name in enumerate(sorted(f for f in os.listdir(clip_dir) if f.startswith("cam_"))):
        os.replace(os.path.join(clip_dir, name), os.path.join(clip_dir, "tmp_%03d.jpg" % i))  # temporary name
    n_camera = 0  # count the camera pictures
    for name in sorted(f for f in os.listdir(clip_dir) if f.startswith("tmp_")):
        os.replace(os.path.join(clip_dir, name), os.path.join(clip_dir, name.replace("tmp_", "cam_")))  # final name
        n_camera += 1
    # 2) what the fly sees, and what its motion cells do
    frames = read_gray(row["path"])  # the gray frames the fly watches
    movie = eye((torch.from_numpy(frames.copy()).float() / 255.0).to(common.DEVICE)[None])  # (1, 100, 1, 721)
    activity = common.run_fly_network(network, movie, common.DT, train=False)[0]  # (100, n_neurons)
    motion = activity[:, torch.as_tensor(motion_index, device=activity.device)]  # only the T4 and T5 cells
    change = (motion[1:] - motion[:-1]).abs().mean(dim=1).cpu().numpy()  # how fast they change, frame by frame
    change = np.concatenate([[change[0]], change])  # same length as the clip
    traces[row["clip"]] = change[::2][:n_camera]  # every 2nd value: one per game picture
    hex_values = movie[0, :, 0].cpu().numpy()  # (100, 721) brightness per eye-pixel
    for i in range(n_camera):
        picture = hex_values[2 * i][nearest]  # paint every pixel with its closest eye-pixel
        picture[outside] = 0.12  # dark gray outside the eye
        Image.fromarray((picture * 255).astype(np.uint8)).save(os.path.join(clip_dir, "eye_%03d.jpg" % i), quality=85)
    chosen.loc[chosen["clip"] == row["clip"], "n_frames"] = n_camera  # remember how many pictures this clip has
    print("exported", row["clip"], "| really a fight:", bool(row["label"]), "| fly's fight probability:", round(row["probability"], 2))

top = max(float(t.max()) for t in traces.values())  # the strongest motion-cell response in any exported clip
for _, row in chosen.iterrows():
    verdict = {"clip": row["clip"], "is_fight": bool(row["label"]), "fight_probability": float(row["probability"]),
               "n_frames": int(row["n_frames"]), "motion_trace": [float(v / top) for v in traces[row["clip"]]]}  # 0..1
    with open(os.path.join(OUT_DIR, row["clip"], "verdict.json"), "w") as file:
        json.dump(verdict, file)  # one small file per clip
manifest = {"clips": list(chosen["clip"]), "fps": GAME_FPS, "guard": GUARD, "guard_accuracy": guard_accuracy}
with open(os.path.join(OUT_DIR, "manifest.json"), "w") as file:
    json.dump(manifest, file)  # the list of clips for the game

fly_right = int(((chosen["probability"] >= 0.5).astype(int) == chosen["label"]).sum())  # how many of these the fly gets right
print("done:", len(chosen), "clips in", OUT_DIR, "| the fly is right on", fly_right, "of them")
print("overall accuracy of this guard in notebook 07:", round(guard_accuracy * 100, 1), "%")
