from __future__ import annotations

import collections
import json
import sys
from pathlib import Path


ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / ".tools" / "unitypy"))

import UnityPy  # noqa: E402
from UnityPy.helpers.TypeTreeGenerator import TypeTreeGenerator  # noqa: E402


bundle_path = ROOT / "Puzzline" / "Puzzline_Data" / "data.unity3d"
environment = UnityPy.load(str(bundle_path))
environment.typetree_generator = TypeTreeGenerator("2021.2.7f1")
environment.typetree_generator.load_local_game(str(ROOT / "Puzzline"))

type_counts = collections.Counter(obj.type.name for obj in environment.objects)
print("Object counts:")
for type_name, count in type_counts.most_common():
    print(f"{type_name}\t{count}")

print("\nRelevant ScriptableObjects:")
script_counts: collections.Counter[str] = collections.Counter()
records: dict[str, list[dict]] = collections.defaultdict(list)
for obj in environment.objects:
    if obj.type.name != "MonoBehaviour":
        continue
    try:
        data = obj.parse_monobehaviour_head()
        script = data.m_Script.deref_parse_as_object()
        script_name = script.m_Name
    except Exception:
        continue
    script_counts[script_name] += 1
    if script_name not in {"OriginalCard", "Deck", "CardLibrary", "LanguageSourceAsset"}:
        continue
    try:
        tree = obj.read_typetree(check_read=False)
    except Exception as exc:
        tree = {"error": str(exc), "m_Name": getattr(data, "m_Name", "")}
    records[script_name].append(tree)

for script_name in ("OriginalCard", "Deck", "CardLibrary", "LanguageSourceAsset"):
    print(f"{script_name}\t{script_counts[script_name]}")
print(f"DeletedEffect\t{script_counts['DeletedEffect']}")

print("\nDeck data:")
for record in records["Deck"]:
    compact = {
        "asset": record.get("m_Name"),
        "name": record.get("<Name>k__BackingField"),
        "start_cards": len(record.get("<StartCards>k__BackingField", [])),
        "deck_cards": len(record.get("<DeckList>k__BackingField", [])),
        "reference_cards": len(record.get("<ReferCard>k__BackingField", [])),
    }
    print(json.dumps(compact, ensure_ascii=False, default=str))

card_names = [record.get("m_Name", "") for record in records["OriginalCard"]]
unique_card_names = sorted(set(card_names))
prefix_counts = collections.Counter(name[:1] for name in unique_card_names if name)
print("\nOriginal card summary:")
print(f"serialized_objects\t{len(card_names)}")
print(f"unique_asset_names\t{len(unique_card_names)}")
for prefix, count in sorted(prefix_counts.items()):
    print(f"prefix_{prefix}\t{count}")
print("examples\t" + ", ".join(unique_card_names[:20]))
