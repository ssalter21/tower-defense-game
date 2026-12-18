# A tower on the tick it releases

Five tower lines, each photographed just after its shot leaves, through the real match at `-Distance 8`, close
enough to read one body. The decision these pictures show is
[ADR-0068](../../adr/0068-an-animation-is-a-score-sampled-by-tick-and-the-release-frame-is-the-shot.md): the
release frame of each line's swing is drawn on the tick the simulation fires, and the shot and its effect are
generated geometry aged by tick. **Every clip, speed and shot in them is unsigned**; they are here so the
person signing them has the frame in front of them.

```powershell
./tools/capture-match-frames.ps1 -Defense docs/frames/tower-release/lines.txt `
    -FocusTower "1,2,3,4,5" -Release 2 -Offsets "m6,0,2,4,7" `
    -Distance 8 -Width 1600 -OutDir docs/frames/tower-release
```

[`lines.txt`](lines.txt) stands the five on the recorded board. `-FocusTower` centres the camera on each tower
by its place in that file, `-Release 2` finds its second release tick, and `-Offsets` writes a frame at each
offset from it — `m6` six ticks before, `p0` on the tick, `p2` two after — by seeking, so every frame is also a
seek landing on that tick. A run writes 25 pictures; the five below are committed and the rest are ignored by
[`../.gitignore`](../.gitignore).

| Frame | Shows |
|---|---|
| `lines-tick-tower1-release2-p2.png` | The Soldier (row 11) through his chop, the steel crescent across the skeleton he struck |
| `lines-tick-tower2-release2-p2.png` | The Archer (row 3) at the end of the release, the arrow's streak running to the body |
| `lines-tick-tower3-release2-p2.png` | The Barbarian (row 17) with the axe down, the gold cleave and its ground ring on the body |
| `lines-tick-tower4-release2-p2.png` | The Mage (row 4) with the violet orb leaving his open left hand, the cast's flash still on the point of the hat |
| `lines-tick-tower5-release2-p7.png` | The Mortar (row 37): the cannonball at 1.6 with its fuse streak and smoke, out of the turret beside the Engineer and over the corridor. `p7` and not `p2`, because at `p2` the shell is still in the turret's smoke |

All five were drawn after every shot was moved onto its hand, weapon or turret and the cannonball took its
1.6 scale. At `-Distance 8` a shot is drawn at its own size; the wider the camera stands the larger it is
drawn, which these close frames do not show — see [the roster's art](../../roster-art.md#what-a-row-is-drawn-as).

`rendered-from.txt` beside them is what the capture leaves behind saying which content it drew, written by
the capture and never by hand; `tools/check-docs.ps1` reads it where a commit date cannot answer.
