# collect every number the poster shows from the saved result files, so nothing is typed by hand
import json, sys
import pandas as pd
d = {}
ft = pd.read_csv("results/final_table.csv")
def row(start):
    r = ft[ft.model.str.startswith(start)].iloc[0]
    return {k: (float(v) if k != "model" else v) for k, v in r.items()}
d["chance"] = row("reference: most common"); d["photo"] = row("reference: photoreceptors")
d["frozen"] = row("baseline 1a"); d["knn"] = row("baseline 1b"); d["tiny"] = row("baseline 2")
d["larger"] = row("reference: larger"); d["proposed"] = row("proposed")
rc = pd.read_csv("results/06_per_class_recall.csv")
d["recall"] = {m: [float(x) for x in g.recall] for m, g in rc.groupby("model", sort=False)}
d["classes"] = list(rc[rc.model == rc.model.iloc[0]]["class"])
l1 = pd.read_csv("results/04_first_grid_log.csv"); l2 = pd.read_csv("results/04_training_log.csv")
d["first_B"] = [float(x) for x in l1[l1.config == "B"].sort_values("epoch").val_macro_f1]
d["second_B"] = [float(x) for x in l2[l2.config == "B"].sort_values("epoch").val_macro_f1]
d["first_after1"] = [float(x) for x in l1[(l1.config != "A") & (l1.epoch == 1)].val_macro_f1]
hp = pd.read_csv("results/proposed_hparams.csv")
d["hparams"] = json.loads(hp.to_json(orient="records"))
later = l2[(l2.config != "A") & (l2.epoch > 0)].groupby("config").val_macro_f1.max()
d["best_later"] = {k: float(v) for k, v in later.items()}
d["counts"] = json.loads(pd.read_csv("results/00_image_counts.csv").to_json(orient="records"))
d["splits"] = json.loads(pd.read_csv("results/00_split_counts.csv").to_json(orient="records"))
d["params"] = json.loads(pd.read_csv("results/03_parameter_counts.csv").to_json(orient="records"))
d["agree"] = json.loads(pd.read_csv("results/06_model_agreement.csv").to_json(orient="records"))
d["timing"] = json.loads(pd.read_csv("results/01_timing.csv").to_json(orient="records"))
json.dump(d, open(sys.argv[1], "w"), indent=1)
print(json.dumps({k: d[k] for k in ["counts", "splits", "classes", "best_later"]}, indent=0)[:1800])
