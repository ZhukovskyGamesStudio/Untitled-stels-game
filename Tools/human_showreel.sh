#!/bin/bash
# A film of a rigged human (Stealth → Human Showreel) in batch: frames in Logs/showreel/<who>/<clip>, then films of them
# with ffmpeg — Logs/showreel/<who>/<clip>.mp4 and all of them one after another in Logs/showreel/<who>.mp4.
# WHO=sysadmin — the person; ONLY=ladder_side,own_tool — these clips; STILL=1 — three frames of every clip, no films;
# GIF=1 — a GIF of every clip next to its film.
P="$(cd "$(dirname "$0")/.." && pwd -W 2>/dev/null || pwd)"
. "$(dirname "${BASH_SOURCE[0]}")/paths.sh"  # UNITY, BLENDER
WHO="${WHO:-sysadmin}"
WHO="$WHO" ONLY="$ONLY" STILL="$STILL" "$UNITY" -batchmode -projectPath "$P" -executeMethod Stealth.EditorTools.HumanShowreel.Batch -logFile "$P/Logs/showreel.log"
code=$?
grep -E "error CS|Exception|\[Showreel\]" "$P/Logs/showreel.log" | head -40
[ -n "$STILL" ] && exit $code
cd "$P/Logs/showreel/$WHO" || exit 1
rm -f list.txt
# every clip's title on its frames (ffmpeg's drawtext crashes here: no fontconfig)
python - "$P" <<'PY'
import glob, os, sys
from PIL import Image, ImageDraw, ImageFont
TITLES = {"turntable": "Модель: вид со всех сторон", "face": "Лицо", "hands": "Кисти: печатает на терминале", "walk_side": "Шаг, сбоку",
          "walk_front": "Шаг, спереди", "run_side": "Бег, сбоку", "run_front": "Бег, спереди", "crouch": "Присел и встал", "crouch_walk": "Шаг в приседе",
          "ladder_side": "Лестница: руки и ноги на перекладинах (IK), сбоку", "ladder_back": "Лестница, сзади", "ladder_front": "Лестница, спереди",
          "ladder_own": "Лестница от первого лица: свои руки на перекладинах", "carry_tool": "Предмет в руке, как видят другие",
          "carry_tablet_walk": "Планшет в руке на ходу", "own_empty": "От первого лица: своё тело, без отдельной руки", "own_tool": "От первого лица: отвёртка в руке модели (IK)",
          "own_tablet_walk": "От первого лица: планшет на ходу", "own_radio_run": "От первого лица: рация на бегу", "own_torch": "От первого лица: фонарь",
          "terminal": "За терминалом", "work": "Работа руками", "sit": "Сидит (в машине)", "down": "Нокаут", "wardrobe": "Гардероб: одежда и причёски меняются",
          "shape_fullness": "Полнота: талия, живот, щёки", "shape_height": "Рост", "shape_shoulders": "Плечи и грудь",
          "shape_hips": "Бёдра", "shape_limbs": "Толщина рук и ног", "shape_neck": "Шея", "shape_sex": "Форма: мужская / женская",
          "shape_walk": "Полнота и плечи на ходу"}
font = ImageFont.truetype(sorted(glob.glob(os.path.join(sys.argv[1], "Assets/_Game/Art/Fonts/*PTSans*Bold*.ttf")) or glob.glob(os.path.join(sys.argv[1], "Assets/_Game/Art/Fonts/*.ttf")))[0], 30)
for clip in sorted(d for d in os.listdir(".") if os.path.isdir(d)):
    text = TITLES.get(clip, clip)
    for path in glob.glob(os.path.join(clip, "f_*.png")):
        im = Image.open(path).convert("RGB")
        d = ImageDraw.Draw(im, "RGBA")
        w = d.textlength(text, font=font)
        x = (im.width - im.height) // 2 if clip.startswith("shape_") else 0      # (inside the square its GIF keeps)
        d.rectangle((x + 16, 16, x + 40 + w, 64), fill=(0, 0, 0, 120))
        d.text((x + 28, 20), text, font=font, fill=(255, 255, 255, 255))
        im.save(path)
PY
for d in */; do
  c="${d%/}"
  ffmpeg -y -loglevel error -framerate 30 -i "$c/f_%04d.png" -c:v libx264 -pix_fmt yuv420p -crf 18 "$c.mp4"
  # GIF=1: a GIF of every clip too (640 wide, 15 frames a second, its own palette) — for a chat
  # (a slider's clip: the person stands still in the middle — the square round them, 540 wide)
  case "$c" in shape_*) frame="crop=ih:ih,scale=540:-1" ;; *) frame="scale=640:-1" ;; esac
  [ -n "$GIF" ] && ffmpeg -y -loglevel error -framerate 30 -i "$c/f_%04d.png" \
      -vf "fps=15,$frame:flags=lanczos,split[a][b];[a]palettegen=max_colors=160[p];[b][p]paletteuse=dither=bayer:bayer_scale=4" "$c.gif"
done
# the film's order: the model, the walks, the ladder, the hands, the busy takes, the wardrobe
for c in turntable face hands walk_side walk_front run_side run_front crouch crouch_walk ladder_side ladder_back ladder_front ladder_own carry_tool carry_tablet_walk own_empty own_tool own_tablet_walk own_radio_run own_torch terminal work sit down shape_fullness shape_height shape_shoulders shape_hips shape_limbs shape_neck shape_sex shape_walk wardrobe; do
  [ -f "$c.mp4" ] && echo "file '$c.mp4'" >> list.txt
done
ffmpeg -y -loglevel error -f concat -safe 0 -i list.txt -c copy "../$WHO.mp4" && echo "film: Logs/showreel/$WHO.mp4"
exit $code
