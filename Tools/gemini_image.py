"""Концепт-картинки для моделей (Gemini, Nano Banana Pro), 18.12.2026.

python Tools/gemini_image.py OUT.png PROMPT_FILE [MODEL] [FROM.png]
  MODEL — пусто или "" = gemini-3-pro-image (Nano Banana Pro); FROM — правка этой картинки
  (следующий уровень постройки: «Edit this image. Keep exactly the same building ...»).
Ключ — в ~/.config/gemini/api_key.txt (ключ из aistudio.google.com/apikey; в репозиторий не класть).
Промпты — Docs/02_Design/Building_Models.md, готовые концепты — Docs/Concepts/Buildings/.
"""
import base64, json, os, sys, urllib.request
out, prompt_file = sys.argv[1], sys.argv[2]
model = sys.argv[3] if len(sys.argv) > 3 and sys.argv[3] else "gemini-3-pro-image"
src = sys.argv[4] if len(sys.argv) > 4 else None
key = open(os.path.expanduser("~/.config/gemini/api_key.txt"), encoding="ascii").read().strip()
prompt = open(prompt_file, encoding="utf-8").read().strip()
parts = []
if src:
    parts.append({"inline_data": {"mime_type": "image/png", "data": base64.b64encode(open(src, "rb").read()).decode()}})
parts.append({"text": prompt})
body = {"contents": [{"role": "user", "parts": parts}],
        "generationConfig": {"responseModalities": ["IMAGE"], "imageConfig": {"aspectRatio": "1:1"}}}
req = urllib.request.Request(f"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent",
                             data=json.dumps(body).encode(), headers={"x-goog-api-key": key, "Content-Type": "application/json"})
try:
    data = json.load(urllib.request.urlopen(req, timeout=300))
except urllib.error.HTTPError as e:
    print("HTTP", e.code, e.read().decode()[:600]); sys.exit(2)
for cand in data.get("candidates", []):
    for p in cand.get("content", {}).get("parts", []):
        d = p.get("inline_data") or p.get("inlineData")
        if d:
            open(out, "wb").write(base64.b64decode(d["data"]))
            print("saved", out, "usage", data.get("usageMetadata", {}).get("totalTokenCount"))
            sys.exit(0)
print("no image", json.dumps(data)[:600]); sys.exit(3)
