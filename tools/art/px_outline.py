# 외곽선 다시 칠하기 (SPRITE_RULES): 고아 픽셀 제거, 1px 구멍 메우기, 실루엣 가장자리를 안쪽 색의 어두운 톤으로 1px 이어 칠함. codex 없음.
# 사용: python tools/art/px_outline.py <png>...   (덮어씀)
import sys, numpy as np
from PIL import Image
from scipy import ndimage as nd
K4 = np.array([[0,1,0],[1,0,1],[0,1,0]])

def outline(im):
    a = np.array(im.convert("RGBA")).astype(float); m = a[..., 3] > 40
    m &= nd.convolve(m.astype(int), K4, mode="constant") > 0                      # 고아 픽셀
    hole = ~m & (nd.convolve(m.astype(int), K4, mode="constant") >= 3)              # 1px 구멍
    m |= hole
    edge = m & (nd.convolve(m.astype(int), K4, mode="constant") < 4)
    inner = m & ~edge
    src = a[..., :3].copy(); src[~inner] = 0; w = inner.astype(float)
    k = np.ones((5, 5)); s = np.stack([nd.convolve(src[..., c], k, mode="constant") for c in range(3)], -1); n = nd.convolve(w, k, mode="constant")
    base = np.where(n[..., None] > 0, s / np.maximum(n, 1)[..., None], a[..., :3])
    out = a.copy()
    alpha = np.where(m, np.maximum(a[..., 3], 0), 0)
    hole_a = nd.maximum_filter(a[..., 3], 3)
    out[..., 3] = np.where(hole, hole_a, alpha)
    out[hole, :3] = base[hole]
    out[edge, :3] = base[edge] * 0.32                                            # 같은 색의 깊은 어두운 톤 (순검정 아님)
    out[~m] = 0
    return Image.fromarray(out.clip(0, 255).astype("uint8"))

if __name__ == "__main__":
    for p in sys.argv[1:]: outline(Image.open(p)).save(p); print("ok", p)
