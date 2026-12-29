#!/usr/bin/env python3
# Copies an APK without its signature and with this computer's home folder blotted out (same length, so nothing moves in a library).   apkscrub.py in.apk out.apk home
import sys,zipfile
a,u,h=sys.argv[1:]; h=h.encode(); r=(b'/'+b'x'*len(h))[:len(h)]; n=0
with zipfile.ZipFile(a) as z, zipfile.ZipFile(u,'w') as o:
    for i in z.infolist():
        if i.filename.startswith('META-INF/') and i.filename.rsplit('.',1)[-1] in ('SF','RSA','MF'): continue
        b=z.read(i); c=b.count(h); n+=c; j=zipfile.ZipInfo(i.filename,i.date_time); j.compress_type=i.compress_type; j.external_attr=i.external_attr; o.writestr(j,b.replace(h,r) if c else b)
print("scrubbed",n,"folder names")
