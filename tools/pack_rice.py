# Lossless sample-data packer: fixed linear predictors (order 0-4) + Rice coding, 4096-sample blocks.
import struct, sys, numpy as np, time
from sf2lib import SF2
src, dst = sys.argv[1], sys.argv[2]
data = open(src,'rb').read()
sf = SF2(src)
o, s = sf.smpl
pre = bytearray(data[:o]); skel_post = data[o+s:]
# make the skeleton a valid SF2 with an empty smpl chunk
assert pre[o-8:o-4] == b'smpl' and pre[o-20:o-16] == b'LIST' and pre[o-12:o-8] == b'sdta'
struct.pack_into('<I', pre, o-4, 0)
struct.pack_into('<I', pre, o-16, struct.unpack_from('<I', pre, o-16)[0] - s)
struct.pack_into('<I', pre, 4, struct.unpack_from('<I', pre, 4)[0] - s)
skel_pre = bytes(pre)
x = np.frombuffer(data, dtype='<i2', count=s//2, offset=o).astype(np.int64)
B = 4096; ESC = 24; ESCBITS = 24
AR = np.arange(32, dtype=np.int64)
def fields_to_bytes(vals, nb):
    maxb = int(nb.max()) if nb.size else 1
    sh = nb[:,None] - 1 - AR[None,:maxb]
    bits = np.where(sh >= 0, (vals[:,None] >> np.maximum(sh,0)) & 1, -1).ravel()
    bits = bits[bits >= 0].astype(np.uint8)
    return np.packbits(bits).tobytes()
blocks = []; t = time.time()
for i in range(0, x.size, B):
    blk = x[i:i+B]
    best = None
    for order in range(0, min(5, blk.size)):
        r = np.diff(blk, n=order) if order else blk
        u = np.where(r >= 0, 2*r, -2*r-1)
        m = u.mean() if u.size else 0.0
        k0 = max(0, int(np.log2(m + 1)))
        for k in (max(0,k0-1), k0, k0+1):
            if k > 20: continue
            q = u >> k
            cost = np.where(q < ESC, q + 1 + k, ESC + 1 + ESCBITS).sum()
            if best is None or cost < best[0]: best = (cost, order, k, u)
    _, order, k, u = best
    q = u >> k
    esc = q >= ESC
    n = u.size
    vals = np.empty(2 + order + 2*n, dtype=np.int64); nb = np.empty_like(vals)
    vals[0] = order; nb[0] = 3; vals[1] = k; nb[1] = 5
    vals[2:2+order] = blk[:order] & 0xffff; nb[2:2+order] = 16
    vals[2+order::2] = 1; nb[2+order::2] = np.where(esc, ESC+1, q+1)
    vals[3+order::2] = np.where(esc, u, u & ((1 << k) - 1)); nb[3+order::2] = np.where(esc, ESCBITS, k)
    keep = nb > 0
    blocks.append(fields_to_bytes(vals[keep], nb[keep]))
    if (i // B) % 5000 == 0: print(i/x.size, time.time()-t, flush=True)
payload = b''.join(blocks)
offs = np.cumsum([0] + [len(b) for b in blocks]).astype('<u4')
hdr = b'ORCR' + struct.pack('<IIIII', 1, len(skel_pre), len(skel_post), x.size, len(blocks))
with open(dst, 'wb') as f:
    f.write(hdr); f.write(skel_pre); f.write(skel_post); f.write(offs.tobytes()); f.write(payload)
print('compressed MB', len(payload)/1e6, 'ratio', len(payload)/s, 'secs', time.time()-t)
