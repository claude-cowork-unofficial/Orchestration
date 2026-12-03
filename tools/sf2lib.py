import struct, sys

def read_chunks(data, off, end):
    out = []
    while off < end:
        cid = data[off:off+4].decode('latin1'); size = struct.unpack_from('<I', data, off+4)[0]
        out.append((cid, off+8, size))
        off += 8 + size + (size & 1)
    return out

class SF2:
    def __init__(self, path):
        self.data = d = open(path,'rb').read()
        assert d[0:4]==b'RIFF' and d[8:12]==b'sfbk'
        self.lists = {}
        for cid, off, size in read_chunks(d, 12, len(d)):
            assert cid=='LIST'
            lt = d[off:off+4].decode()
            self.lists[lt] = {c:(o,s) for c,o,s in read_chunks(d, off+4, off+size)}
            self.lists[lt+'_order'] = [c for c,o,s in read_chunks(d, off+4, off+size)]
        pd = self.lists['pdta']
        def recs(name, fmt):
            o,s = pd[name]; n = struct.calcsize(fmt)
            return [struct.unpack_from(fmt, d, o+i*n) for i in range(s//n)]
        self.phdr = recs('phdr','<20sHHHIII')
        self.pbag = recs('pbag','<HH')
        self.pmod = recs('pmod','<HHhHH')
        self.pgen = recs('pgen','<HH')
        self.inst = recs('inst','<20sH')
        self.ibag = recs('ibag','<HH')
        self.imod = recs('imod','<HHhHH')
        self.igen = recs('igen','<HH')
        self.shdr = recs('shdr','<20sIIIIIBbHH')
        self.smpl = pd and self.lists['sdta'].get('smpl')
        self.sm24 = self.lists['sdta'].get('sm24')

    def presets(self):
        out=[]
        for i,p in enumerate(self.phdr[:-1]):
            name=p[0].split(b'\0')[0].decode('latin1')
            out.append((p[2],p[1],name,i))
        return out

    def preset_instruments(self, pi):
        insts=set()
        b0=self.phdr[pi][3]; b1=self.phdr[pi+1][3]
        for b in range(b0,b1):
            g0=self.pbag[b][0]; g1=self.pbag[b+1][0]
            for g in range(g0,g1):
                if self.pgen[g][0]==41: insts.add(self.pgen[g][1])
        return insts

    def inst_samples(self, ii):
        s=set()
        b0=self.inst[ii][1]; b1=self.inst[ii+1][1]
        for b in range(b0,b1):
            g0=self.ibag[b][0]; g1=self.ibag[b+1][0]
            for g in range(g0,g1):
                if self.igen[g][0]==53: s.add(self.igen[g][1])
        return s

    def sample_closure(self, samples):
        s=set(samples); changed=True
        while changed:
            changed=False
            for x in list(s):
                link=self.shdr[x][8]; typ=self.shdr[x][9]
                if typ in (2,4,8) and link not in s and link < len(self.shdr)-1:
                    s.add(link); changed=True
        return s

    def sample_bytes(self, samples):
        return sum((self.shdr[x][2]-self.shdr[x][1]+46)*2 for x in samples)
