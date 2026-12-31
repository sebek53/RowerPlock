"""Przeliczenia współrzędnych: WGS84 -> PL-1992 (EPSG:2180)."""
import math
def pl1992(lat, lon):
    a,f=6378137.0,1/298.257222101; e2=f*(2-f); n=f/(2-f)
    k0,l0,fe,fn=0.9993,math.radians(19),500000,-5300000
    A=a/(1+n)*(1+n*n/4+n**4/64)
    al=[n/2-2*n*n/3+5*n**3/16, 13*n*n/48-3*n**3/5, 61*n**3/240]
    p,l=math.radians(lat),math.radians(lon)-l0; e=math.sqrt(e2)
    t=math.sinh(math.atanh(math.sin(p))-e*math.atanh(e*math.sin(p)))
    xi,eta=math.atan2(t,math.cos(l)),math.asinh(math.sin(l)/math.hypot(t,math.cos(l)))
    x=xi+sum(c*math.sin(2*(j+1)*xi)*math.cosh(2*(j+1)*eta) for j,c in enumerate(al))
    y=eta+sum(c*math.cos(2*(j+1)*xi)*math.sinh(2*(j+1)*eta) for j,c in enumerate(al))
    return fe+k0*A*y, fn+k0*A*x     # wschód, północ
