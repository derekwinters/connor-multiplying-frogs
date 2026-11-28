"""The frog's hop is one leg motion, and the three places that describe it agree.

Derek (#536): *"It should just be a single leg motion, not two motions like today.
It looks like the second hop motion happens mid-air."* The Hop clip used to fling
the back legs out behind twice - once at take-off, and again at a "reach" key late
in the hop while the frog was still off the pad.

The clip is authored in tools/art/frog_model.py (POSES and HOP_KEYS), and two
other places mirror its key progress points: FrogPose's constants in Core, and
the table "The frog through a hop" in docs/specs/ui/game-board.md. These tests
read all three as text - the script needs Blender to run, so it is parsed, not
imported - and pin:

- the clip begins and ends on the sit pose;
- the back legs are driven out behind at take-off and stay out, key after key,
  until the frog begins to land - one run of legs-out keys, so the legs extend
  once and fold back once per hop. Derek, on the same pull request: *"have the
  legs stay extended, until it begins to land."*;
- the legs stay out through the flight: the frog is off the pad (a lifted key)
  somewhere inside that run;
- FrogPose's progress constants are exactly the clip's non-sit key points;
- the spec table lists exactly those points.
"""

import ast
import re
import unittest
from pathlib import Path

REPO_ROOT = Path(__file__).resolve().parents[3]
FROG_MODEL = REPO_ROOT / "tools" / "art" / "frog_model.py"
FROG_POSE = REPO_ROOT / "Assets" / "Scripts" / "Core" / "FrogPose.cs"
GAME_BOARD = REPO_ROOT / "docs" / "specs" / "ui" / "game-board.md"

# A back thigh pointing this far behind the frog (+Y is behind it, in the
# script's frame) is a leg driven out, not one folded under the haunches.
LEGS_OUT_BEHIND = 0.5


def module_constant(name):
    """A top-level literal assignment in frog_model.py, evaluated."""
    tree = ast.parse(FROG_MODEL.read_text(encoding="utf-8"))
    for node in tree.body:
        if isinstance(node, ast.Assign) and any(
            isinstance(t, ast.Name) and t.id == name for t in node.targets
        ):
            return node.value
    raise AssertionError(f"frog_model.py has no {name}")


def hop_keys():
    return ast.literal_eval(module_constant("HOP_KEYS"))


def poses():
    """POSES, as {name: {"back": ..., "front": ...}} - the literal parts only."""
    node = module_constant("POSES")
    result = {}
    for key, value in zip(node.keys, node.values):
        fields = {}
        for kw in value.keywords:
            if kw.arg in ("back", "front"):
                fields[kw.arg] = ast.literal_eval(kw.value)
        result[ast.literal_eval(key)] = fields
    return result


def back_legs_out(pose):
    thigh = pose["back"][0]
    return thigh[1] > LEGS_OUT_BEHIND


class HopClipTests(unittest.TestCase):
    def test_the_hop_begins_and_ends_sitting(self):
        keys = hop_keys()
        self.assertEqual(keys[0], (0.0, "sit"))
        self.assertEqual(keys[-1], (1.0, "sit"))

    def test_the_hop_keys_run_forward_through_the_hop(self):
        points = [key[0] for key in hop_keys()]
        self.assertEqual(points, sorted(set(points)))

    def test_a_lifted_key_says_how_high(self):
        for key in hop_keys():
            if len(key) > 2:
                self.assertGreater(key[2], 0.0, key)

    def legs_out(self):
        all_poses = poses()
        return [back_legs_out(all_poses[key[1]]) for key in hop_keys()]

    def test_the_back_legs_drive_out_once_per_hop(self):
        # One run of legs-out keys: out once, in once (#536).
        runs = "".join("1" if out else "0" for out in self.legs_out())
        self.assertRegex(runs, r"^0+1+0+$", "the back legs must extend once and fold once per hop (#536)")

    def test_the_legs_stay_extended_until_the_frog_begins_to_land(self):
        # Out from take-off, held through the flight, folding only as it lands:
        # every key between the first legs-out key and the final sit is
        # legs-out, and at least one of them is in the air.
        keys = hop_keys()
        out = self.legs_out()
        first = out.index(True)
        held = keys[first:-1]
        self.assertTrue(all(out[first:-1]), f"the legs fold before landing: {held}")
        self.assertTrue(
            any(len(key) > 2 for key in held),
            "the legs-out keys never leave the pad: the frog must fly with its legs extended",
        )

    def test_every_pose_the_hop_uses_is_defined_and_no_unused_pose_is(self):
        used = {key[1] for key in hop_keys()}
        self.assertEqual(used, set(poses()))


class MirrorsTests(unittest.TestCase):
    def non_sit_points(self):
        return [key[0] for key in hop_keys() if key[1] != "sit"]

    def test_frogpose_constants_are_the_clips_key_points(self):
        source = FROG_POSE.read_text(encoding="utf-8")
        constants = [
            float(v)
            for v in re.findall(r"public const float \w+Progress = ([0-9.]+)f;", source)
        ]
        self.assertEqual(constants, self.non_sit_points())

    def test_the_spec_table_lists_the_clips_key_points(self):
        text = GAME_BOARD.read_text(encoding="utf-8")
        section = text.split("### The frog through a hop", 1)[1].split("\n### ", 1)[0]
        rows = re.findall(r"^\| [^|]+ \| ([0-9.]+) \|", section, flags=re.MULTILINE)
        self.assertEqual([float(r) for r in rows], self.non_sit_points())


if __name__ == "__main__":
    unittest.main()
