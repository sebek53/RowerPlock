"""Wspólne: OSM w układzie gry, ortofoto, teren. Układ: x wschód, y północ (obrócone o ok. 13 st., jak w starej mapie)."""
import json,math,sys
import numpy as np
from geo import pl1992
SR=(52.5525505,19.6906797); KX=111320*math.cos(math.radians(SR[0]))
A=np.array([3.1,13.3]);B=np.array([-14.0,-60.8]); OY=(A-B)/np.linalg.norm(A-B); OX=np.array([OY[1],-OY[0]]); PO=A-OY*20
def lok(lat,lon):
    d=np.array([(lon-SR[1])*KX,(lat-SR[0])*111320])-PO; return (float(d@OX),float(d@OY))
# przeliczenie układ gry -> PL-1992 (afiniczne, dopasowane w punktach siatki)
_g=[(a,o) for a in np.linspace(52.548,52.555,6) for o in np.linspace(19.681,19.697,6)]
_L=np.array([[*lok(*g),1] for g in _g]); _P=np.array([pl1992(*g) for g in _g])
DO_PL,_r,_,_=np.linalg.lstsq(_L,_P,rcond=None)
Z_PL=np.linalg.inv(np.vstack([DO_PL.T,[0,0,1]]))
def do_pl(p): p=np.atleast_2d(np.asarray(p,float)); return np.c_[p,np.ones(len(p))]@DO_PL
def z_pl(p): p=np.atleast_2d(np.asarray(p,float)); return (np.c_[p,np.ones(len(p))]@Z_PL.T)[:,:2]
X0,Y1=546230,521260
# Obszar Starego Miasta w układzie gry; północny brzeg styka się z kadrem osiedla
OBSZAR_MIASTA=[(-477,-544),(-440,-1440),(480,-1440),(480,-333)]
def do_px(p): q=do_pl(p); return np.c_[(q[:,0]-X0)*10,(Y1-q[:,1])*10]
def z_px(q): q=np.atleast_2d(q); return z_pl(np.c_[X0+q[:,0]/10,Y1-q[:,1]/10])
def osm(sciezka='dane/osiedle.json'):
    d=json.load(open(sciezka,encoding='utf8'))['elements']
    nd={};tn={}
    for e in d:
        if e['type']=='node':
            nd[e['id']]=lok(e['lat'],e['lon'])
            if e.get('tags'): tn[e['id']]=e['tags']
    dr={};tg={}
    for e in d:
        if e['type']=='way':
            dr[e['id']]=e['nodes']
            if e.get('tags'): tg[e['id']]=e['tags']
    rel=[e for e in d if e['type']=='relation' and e.get('tags')]
    return nd,tn,dr,tg,rel
