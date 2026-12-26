# Turns simple shapes (ellipses, polygons, thick lines) into 0/1 drawings of many sizes.
import math,zlib,struct
class D:
    def __init__(s,color,moves='walk'): s.color=color;s.moves=moves;s.sh=[]
    def E(s,cx,cy,rx,ry,m,only=None): s.sh.append(('E',(cx,cy,rx,ry),m,only)); return s
    def P(s,pts,m,only=None): s.sh.append(('P',pts,m,only)); return s
    def L(s,pts,w,m,only=None):
        for a,b in zip(pts,pts[1:]): s.sh.append(('L',(a,b,w),m,only))
        return s
    def eye(s,x,y,r=.55): s.sh.append(('O',(x,y,r),'o',None)); return s
    def box(s):
        X=[];Y=[]
        for k,g,m,o in s.sh:
            if k=='E': X+=[g[0]-g[2],g[0]+g[2]];Y+=[g[1]-g[3],g[1]+g[3]]
            elif k=='P': X+=[p[0] for p in g];Y+=[p[1] for p in g]
            elif k=='L':
                for p in g[:2]: X+=[p[0]-g[2]/2,p[0]+g[2]/2];Y+=[p[1]-g[2]/2,p[1]+g[2]/2]
        return min(X),min(Y),max(X),max(Y)
    def ras(s,k):
        x0,y0,x1,y1=s.box(); W=math.ceil((x1-x0)*k)+1;H=math.ceil((y1-y0)*k)+1
        g=[[' ']*W for _ in range(H)]; h=.5/k
        for kind,a,m,only in s.sh:
            if kind=='O':
                if k<.62: continue
                n=max(1,round(a[2]*2*k)); cx=int((a[0]-x0)*k-(n-1)/2+.0);cy=int((a[1]-y0)*k-(n-1)/2)
                for yy in range(cy,cy+n):
                    for xx in range(cx,cx+n):
                        if 0<=yy<H and 0<=xx<W: g[yy][xx]='o'
                continue
            for j in range(H):
                y=y0+(j+.5)/k
                for i in range(W):
                    x=x0+(i+.5)/k
                    if kind=='E': ok=((x-a[0])/max(a[2],h))**2+((y-a[1])/max(a[3],h))**2<=1
                    elif kind=='L':
                        (ax,ay),(bx,by),w=a; dx,dy=bx-ax,by-ay; L=dx*dx+dy*dy
                        t=0 if L==0 else max(0,min(1,((x-ax)*dx+(y-ay)*dy)/L))
                        ok=math.hypot(x-ax-t*dx,y-ay-t*dy)<=max(w/2,h*1.02)
                    else:
                        ok=False;n=len(a)
                        for q in range(n):
                            (xa,ya),(xb,yb)=a[q],a[(q+1)%n]
                            if (ya>y)!=(yb>y) and x<(xb-xa)*(y-ya)/(yb-ya)+xa: ok=not ok
                    if ok and (only is None or g[j][i] in only): g[j][i]=m
        r=[''.join(q) for q in g]
        while r and not r[0].strip(): r.pop(0)
        while r and not r[-1].strip(): r.pop()
        l=min(len(q)-len(q.lstrip()) for q in r if q.strip()); return [q[l:].rstrip() for q in r]
def bits(r): return sum(c!=' ' for q in r for c in q)
def sizes(d,targets=(12,22,36,56,84,120,165,220,290,380,495)):
    allr={}
    for i in range(18,190): r=d.ras(i/100); allr[bits(r)]=r
    out=[];last=0
    for t in targets:
        c=[b for b in allr if last*1.12<b<=t]
        if c: last=max(c); out.append(allr[last])
    return out
B={'d':.35,'+':.35,'o':0,'n':1.8,'b':1.6,'5':.35,'6':.35,'7':.35,'8':.35}
def png(path,cells,cols,cw,ch,px=5):
    rows=-(-len(cells)//cols);W=cols*cw*px;H=rows*ch*px;buf=bytearray(b'\x07\x11\x0b'*(W*H))
    for n,(r,color) in enumerate(cells):
        ox=(n%cols)*cw+(cw-max(map(len,r)))//2;oy=(n//cols)*ch+(ch-len(r))//2
        c=[int(color[i:i+2],16) for i in(0,2,4)]
        for y,q in enumerate(r):
            for x,m in enumerate(q):
                if m in' o':continue
                k=B.get(m,.9);v=bytes(min(255,int(e*k)) for e in c)
                for yy in range((oy+y)*px,(oy+y)*px+px-1):
                    for xx in range((ox+x)*px,(ox+x)*px+px-1):
                        if 0<=yy<H and 0<=xx<W: buf[(yy*W+xx)*3:(yy*W+xx)*3+3]=v
    raw=b''.join(b'\0'+bytes(buf[y*W*3:(y+1)*W*3]) for y in range(H))
    ck=lambda t,d:struct.pack('>I',len(d))+t+d+struct.pack('>I',zlib.crc32(t+d))
    open(path,'wb').write(b'\x89PNG\r\n\x1a\n'+ck(b'IHDR',struct.pack('>IIBBBBB',W,H,8,2,0,0,0))+ck(b'IDAT',zlib.compress(raw))+ck(b'IEND',b''))
