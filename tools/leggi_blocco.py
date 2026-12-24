#!/usr/bin/env python3
"""Nomi delle funzioni in stall.txt (blocchi lunghi sulla Vita).
uso: leggi_blocco.py <stall.txt> <elf> [--salta N] [--sposta]
--sposta: l'elf è di una build vicina ma non la stessa; per ogni zona trova lo spostamento che fa cadere più indirizzi
di ritorno subito dopo una chiamata. Senza, si tengono solo gli indirizzi che seguono una chiamata."""
import bisect,re,struct,subprocess,sys
a=sys.argv; skip=int(a[a.index('--salta')+1]) if '--salta' in a else 0
elf=open(a[2],'rb').read(); txt=elf[0x1000:0x1000+0x4811000]
S=[]
for l in subprocess.run(['arm-vita-eabi-nm','-nC',a[2]],capture_output=True,text=True).stdout.splitlines():
    p=l.split(maxsplit=2)
    if len(p)==3 and p[1] in 'tTwW' and p[2][0]!='$': S.append(((int(p[0],16)&~1)-0x81000000,p[2]))
K=[s[0] for s in S]; end=next(s[0] for s in S if s[1]=='_fini')
def ret(o):
    if o<4 or o>=end: return False
    x,y=struct.unpack_from('<HH',txt,o-4)
    return (x&0xF800)==0xF000 and (y&0xC000)==0xC000 or (y&0xFF87)==0x4780
R=[]
for l in list(open(a[1]))[skip:]:
    m=re.search(r'frame (\d+) begun (\d+) ms.*?pc 0x(\w+) \(text\+0x(\w+)\)',l)
    if m: R.append((m[1],m[2],int(m[3],16),int(m[4],16),[int(x,16) for x in re.findall(r'\]0x(\w+)',l)]))
D={}; Z=0x40000
if '--sposta' in a:
    W=[x for r in R for x in r[4] if x<end]
    for z in {x//Z for x in W}:
        v=[x for x in W if x//Z==z]; D[z]=max(sorted(range(-0x1000,0x1000,2),key=abs),key=lambda d:sum(ret(x+d) for x in v))
def name(x): i=bisect.bisect(K,x)-1; return S[i][1]
for r in R:
    out=[]
    for x in r[4]:
        o=x+D.get(x//Z,0)
        if x<end and ret(o):
            n=name(o)
            if not out or out[-1]!=n: out.append(n)
    p=r[3]+D.get(r[3]//Z,0)
    print(f'\n## frame {r[0]} {r[1]} ms, pc {name(p) if r[3] else hex(r[2])}'); print('   '+'\n   '.join(out))
