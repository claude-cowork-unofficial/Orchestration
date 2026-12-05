import sys
from sf2lib import SF2
from sf2subset import build
ms=SF2(sys.argv[2])
gu=SF2(sys.argv[3])
sel=[(ms,0,0,0,0,'Grand Piano')]
for p in (6,8,9,10,14,19,24,40,41,42,43,46,47,52,53,56,57,58,60,68,69,70,71,72,73):
    sel.append((gu,0,p,0,p,None))
for bank in (20,25,30,40,50):
    for art in (45,48,49):
        sel.append((ms,bank,art,bank,art,None))
# jazz instruments (MuseScore General): vibraphone, jazz guitar, upright bass, harmon trumpet, saxes, jazz and brush kits
for b,p in ((0,11),(0,26),(0,32),(0,59),(0,65),(0,66),(0,67),(128,32),(128,40)):
    sel.append((ms,b,p,b,p,None))
n=build(sel, sys.argv[1])
print('sample bytes', n/1e6)
