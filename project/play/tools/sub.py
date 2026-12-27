def sub(p,a,b):
    raw=open(p,'rb').read(); crlf=b'\r\n' in raw
    if crlf: a=a.replace('\n','\r\n'); b=b.replace('\n','\r\n')
    a=a.encode(); b=b.encode(); assert raw.count(a)==1,(p,a,raw.count(a)); out=raw.replace(a,b); open(p,'wb').write(out)
