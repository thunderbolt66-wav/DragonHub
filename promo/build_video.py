import os, sys, math, wave, subprocess, threading, http.server, socketserver
import numpy as np
from PIL import Image
from playwright.sync_api import sync_playwright

ROOT = r"C:\Users\ojasp\.gemini\antigravity\scratch\DragonHub"
PROMO = os.path.join(ROOT, "promo")
DOCS = os.path.join(ROOT, "docs")
FRAMES = os.path.join(PROMO, "frames")
os.makedirs(FRAMES, exist_ok=True)
os.makedirs(DOCS, exist_ok=True)

SR = 48000
DUR = 12.0

def make_audio(wav_path):
    n = int(SR * DUR)
    t = np.arange(n) / SR
    mix = np.zeros(n, dtype=np.float64)

    # 120 BPM = 0.5s per beat
    for b in range(24):
        bt = b * 0.5
        i0 = int(bt * SR)
        # Kick on every beat after t=1.5s, soft pulse before
        kl = int(0.18 * SR)
        if i0 + kl < n:
            kt = np.arange(kl) / SR
            f0 = 135.0 if b >= 4 else 90.0
            amp = 0.42 if b >= 4 else 0.16
            freq = 44.0 + (f0 - 44.0) * np.exp(-kt / 0.035)
            phase = 2 * np.pi * np.cumsum(freq) / SR
            kick = amp * np.sin(phase) * np.exp(-kt / 0.08)
            mix[i0:i0+kl] += kick
        # Crisp hi-hat on offbeats after drop
        if b >= 4:
            ht0 = int((bt + 0.25) * SR)
            hl = int(0.05 * SR)
            if ht0 + hl < n:
                ht = np.arange(hl) / SR
                rng = np.random.default_rng(100 + b)
                hat = 0.08 * rng.standard_normal(hl) * np.exp(-ht / 0.014)
                mix[ht0:ht0+hl] += hat

    # Subtle sub-bass pad after drop (t >= 2.0s)
    pad_env = np.clip((t - 2.0) / 0.3, 0, 1) * np.clip((11.8 - t) / 0.5, 0, 1)
    mix += 0.12 * pad_env * np.sin(2 * np.pi * 55.0 * t)

    # UI Clicks at 1.5, 5.2, 8.6
    for tc in [1.5, 5.2, 8.6]:
        i0 = int(tc * SR)
        cl = int(0.04 * SR)
        if i0 + cl < n:
            ct = np.arange(cl) / SR
            click = 0.35 * np.sin(2 * np.pi * 1400 * ct) * np.exp(-ct / 0.008)
            mix[i0:i0+cl] += click

    # Morph whooshes at 1.7, 4.7, 7.7, 10.0
    for tw in [1.7, 4.7, 7.7, 10.0]:
        i0 = int(tw * SR)
        wl = int(0.22 * SR)
        if i0 + wl < n:
            wt = np.arange(wl) / SR
            rng = np.random.default_rng(int(tw * 100))
            env = np.sin(np.pi * wt / 0.22)
            whoosh = 0.10 * env * rng.standard_normal(wl)
            mix[i0:i0+wl] += whoosh

    # Finale chord at 10.15s
    i0 = int(10.15 * SR)
    fl = n - i0
    ft = np.arange(fl) / SR
    chord = 0.14 * (np.sin(2*np.pi*220*ft) + np.sin(2*np.pi*277.18*ft) + np.sin(2*np.pi*329.63*ft)) * np.exp(-ft / 1.1)
    mix[i0:] += chord

    peak = np.max(np.abs(mix))
    if peak > 0:
        mix = mix / peak * 0.90
    pcm = (mix * 32767).astype(np.int16)
    with wave.open(wav_path, "wb") as wf:
        wf.setnchannels(1)
        wf.setsampwidth(2)
        wf.setframerate(SR)
        wf.writeframes(pcm.tobytes())

class QuietHandler(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=PROMO, **kwargs)
    def log_message(self, format, *args):
        pass

def main():
    mode = sys.argv[1] if len(sys.argv) > 1 else "full"
    with socketserver.TCPServer(("127.0.0.1", 0), QuietHandler) as httpd:
        port = httpd.server_address[1]
        th = threading.Thread(target=httpd.serve_forever, daemon=True)
        th.start()
        url = f"http://127.0.0.1:{port}/index.html"

        with sync_playwright() as p:
            browser = p.chromium.launch(channel="msedge", headless=True)
            page = browser.new_page(viewport={"width": 1280, "height": 720})
            page.goto(url)
            page.wait_for_function("window.__READY === true")

            if mode == "stills":
                times = [0.8, 2.6, 5.8, 8.8, 11.0]
                imgs = []
                for idx, tm in enumerate(times):
                    page.evaluate(f"window.seek({tm})")
                    p_img = os.path.join(PROMO, f"still_{idx}.png")
                    page.screenshot(path=p_img)
                    imgs.append(Image.open(p_img).resize((640, 360), Image.LANCZOS))
                sheet = Image.new("RGB", (640 * 3, 360 * 2), (15, 17, 20))
                for idx, im in enumerate(imgs):
                    sheet.paste(im, ((idx % 3) * 640, (idx // 3) * 360))
                sheet.save(os.path.join(PROMO, "contact_sheet.png"))
                print("Saved contact_sheet.png")
            else:
                fps = 30
                total = int(DUR * fps)
                for f in range(total):
                    tm = f / fps
                    page.evaluate(f"window.seek({tm:.4f})")
                    page.screenshot(path=os.path.join(FRAMES, f"f{f:04d}.png"))
                    if f % 60 == 0:
                        print(f"Rendered {f}/{total} frames")

                wav_path = os.path.join(PROMO, "audio.wav")
                make_audio(wav_path)

                mp4_out = os.path.join(DOCS, "dragon-hub-launch.mp4")
                subprocess.run([
                    "ffmpeg", "-y", "-framerate", str(fps),
                    "-i", os.path.join(FRAMES, "f%04d.png"),
                    "-i", wav_path,
                    "-c:v", "libx264", "-preset", "medium", "-crf", "17",
                    "-pix_fmt", "yuv420p", "-c:a", "aac", "-b:a", "192k",
                    "-shortest", mp4_out
                ], check=True)

                gif_out = os.path.join(DOCS, "promo_preview.gif")
                subprocess.run([
                    "ffmpeg", "-y", "-i", mp4_out,
                    "-vf", "fps=15,scale=960:-1:flags=lanczos,split[s0][s1];[s0]palettegen=max_colors=128[p];[s1][p]paletteuse=dither=bayer",
                    gif_out
                ], check=True)
                print("Built MP4 and GIF successfully.")

            browser.close()
        httpd.shutdown()

if __name__ == "__main__":
    main()
