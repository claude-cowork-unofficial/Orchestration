# Build a merged/subset SF2 from several source SF2 files.
import struct, sys
from sf2lib import SF2

def build(selections, out_path):
    """selections: list of (sf2obj, src_bank, src_prog, dst_bank, dst_prog, name)"""
    phdr=[]; pbag=[]; pmod=[]; pgen=[]
    inst=[]; ibag=[]; imod=[]; igen=[]
    shdr=[]; smpl=bytearray()
    inst_map={}   # (id(sf), src_inst) -> new index
    samp_map={}   # (id(sf), src_sample) -> new index
    pending_links=[]
    def add_sample(sf, si):
        key=(id(sf),si)
        if key in samp_map: return samp_map[key]
        n,st,en,ls,le,sr,op,cor,link,typ=sf.shdr[si]
        o,_=sf.smpl
        data=sf.data[o+st*2:o+en*2]
        newst=len(smpl)//2
        smpl.extend(data); smpl.extend(b'\0'*92)
        idx=len(shdr)
        shdr.append([n,newst,newst+(en-st),newst+(ls-st),newst+(le-st),sr,op,cor,link,typ])
        samp_map[key]=idx
        if typ in (2,4,8): pending_links.append((sf,idx,link))
        return idx
    def add_inst(sf, ii):
        key=(id(sf),ii)
        if key in inst_map: return inst_map[key]
        idx=len(inst); inst.append([sf.inst[ii][0], len(ibag)])
        inst_map[key]=idx
        for b in range(sf.inst[ii][1], sf.inst[ii+1][1]):
            ibag.append([len(igen), len(imod)])
            for g in range(sf.ibag[b][0], sf.ibag[b+1][0]):
                op,amt=sf.igen[g]
                if op==53: amt=add_sample(sf, amt)
                igen.append([op,amt])
            for m in range(sf.ibag[b][1], sf.ibag[b+1][1]):
                imod.append(list(sf.imod[m]))
        return idx
    for sf,sb,sp,db,dp,name in selections:
        pi=[i for b,p,n,i in sf.presets() if b==sb and p==sp]
        assert pi, (sb,sp)
        pi=pi[0]
        nm=(name or sf.phdr[pi][0].split(b'\0')[0].decode('latin1'))[:19].encode('latin1')
        phdr.append([nm.ljust(20,b'\0'), dp, db, len(pbag), 0,0,0])
        for b in range(sf.phdr[pi][3], sf.phdr[pi+1][3]):
            pbag.append([len(pgen), len(pmod)])
            for g in range(sf.pbag[b][0], sf.pbag[b+1][0]):
                op,amt=sf.pgen[g]
                if op==41: amt=add_inst(sf, amt)
                pgen.append([op,amt])
            for m in range(sf.pbag[b][1], sf.pbag[b+1][1]):
                pmod.append(list(sf.pmod[m]))
    # resolve stereo links (add partner samples if missing)
    while pending_links:
        sf,idx,link=pending_links.pop()
        shdr[idx][8]=add_sample(sf, link)
    # terminals
    phdr.append([b'EOP'.ljust(20,b'\0'),0,0,len(pbag),0,0,0])
    pbag.append([len(pgen),len(pmod)]); pmod.append([0,0,0,0,0]); pgen.append([0,0])
    inst.append([b'EOI'.ljust(20,b'\0'), len(ibag)])
    ibag.append([len(igen),len(imod)]); imod.append([0,0,0,0,0]); igen.append([0,0])
    shdr.append([b'EOS'.ljust(20,b'\0'),0,0,0,0,0,0,0,0,0])
    def chunk(cid, payload):
        b=cid.encode()+struct.pack('<I',len(payload))+payload
        if len(payload)&1: b+=b'\0'
        return b
    def lst(t, chunks):
        p=t.encode()+b''.join(chunks); return chunk('LIST', p)
    info=lst('INFO',[chunk('ifil',struct.pack('<HH',2,1)), chunk('isng',b'EMU8000\0'), chunk('INAM',b'Orchestrion Bank\0\0'),
                     chunk('ICOP',b'MIT/CC0/PD: MuseScore_General HQ (S. Christian Collins, VSCO2 CE), GeneralUser GS v2 (S. Christian Collins)\0')])
    sdta=lst('sdta',[chunk('smpl',bytes(smpl))])
    def pack(fmt, rows): return b''.join(struct.pack(fmt,*r) for r in rows)
    pdta=lst('pdta',[chunk('phdr',pack('<20sHHHIII',phdr)), chunk('pbag',pack('<HH',pbag)), chunk('pmod',pack('<HHhHH',pmod)),
                     chunk('pgen',pack('<HH',[(o,a & 0xffff) for o,a in pgen])), chunk('inst',pack('<20sH',inst)), chunk('ibag',pack('<HH',ibag)),
                     chunk('imod',pack('<HHhHH',imod)), chunk('igen',pack('<HH',[(o,a & 0xffff) for o,a in igen])), chunk('shdr',pack('<20sIIIIIBbHH',shdr))])
    body=b'sfbk'+info+sdta+pdta
    open(out_path,'wb').write(b'RIFF'+struct.pack('<I',len(body))+body)
    return len(smpl)
