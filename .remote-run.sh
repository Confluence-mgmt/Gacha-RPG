set -uo pipefail
git lfs pull -I "client/Assets/Art/**,client/Assets/Game/**,art-src/units/*/still/pixels/**" 2>&1 | tail -2
export HERO_CUTINS=u01 HERO_PHONE=1
HERO_SCALE=1 HERO_MS=300,700,1300,1800 dotnet test client/Dotnet/Tests --filter Name~OfEachHero 2>&1 | grep -vE 'warning|->|Restored' | tail -40
HERO_PHONE=0 HERO_SCALE=.5 HERO_MS=700,1300 dotnet test client/Dotnet/Tests --no-build --filter Name~OfEachHero 2>&1 | tail -2
HERO_PHONE=2 HERO_SCALE=.5 HERO_MS=300,700,1300,1800 dotnet test client/Dotnet/Tests --no-build --filter Name~OfEachHero 2>&1 | tail -2
python3 - <<'P'
import glob,zlib,struct,base64
for f in sorted(glob.glob("client/Build/effects/heroes/*.ppm")):
    d=open(f,"rb").read(); h=d.split(b"\n",3); w,hh=map(int,h[1].split()); px=h[3][-w*hh*3:]
    raw=b"".join(b"\0"+px[y*w*3:(y+1)*w*3] for y in range(hh))
    c=lambda t,b: struct.pack(">I",len(b))+t+b+struct.pack(">I",zlib.crc32(t+b))
    png=b"\x89PNG\r\n\x1a\n"+c(b"IHDR",struct.pack(">IIBBBBB",w,hh,8,2,0,0,0))+c(b"IDAT",zlib.compress(raw,9))+c(b"IEND",b"")
    print("FILE",f.split("/")[-1],w,hh); print("TXT",open(f+".txt").read().replace("\n","|"))
    b=base64.b64encode(png).decode(); print("\n".join("B64 "+b[i:i+3000] for i in range(0,len(b),3000))); print("END")
P
unset HERO_CUTINS; dotnet test client/Dotnet/Tests --no-build --filter 'FullyQualifiedName~HeroCutInTests|FullyQualifiedName~ShowcaseTests|FullyQualifiedName~CutOutTests|FullyQualifiedName~CutInTests' 2>&1 | grep -vE 'warning|^\s*$' | tail -30
