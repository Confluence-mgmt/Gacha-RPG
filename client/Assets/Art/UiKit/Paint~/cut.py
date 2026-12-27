#   LOOK_WORK=<folder> python3 cut.py <unit>=<key picture> ...      writes hero_<unit>.png there. isnet.onnx must lie there: isnet-anime.onnx of github.com/danielgatis/rembg
# hero cut-outs by the anime matting net (isnet-anime by SkyTNT, Apache-2.0; the file comes from rembg, MIT)
import os
import numpy as np,onnxruntime as ort,sys
from PIL import Image
s=ort.InferenceSession(os.environ['LOOK_WORK']+'/isnet.onnx')
def cut(p):
    im=Image.open(p).convert('RGB');a=np.asarray(im.resize((1024,1024),Image.LANCZOS)).astype('f4');a=a/a.max()-np.array([.485,.456,.406],'f4')
    m=s.run(None,{s.get_inputs()[0].name:a.transpose(2,0,1)[None].astype('f4')})[0][0,0];m=(m-m.min())/(m.max()-m.min())
    return im,Image.fromarray((m*255).astype('u1')).resize(im.size,Image.LANCZOS)
if __name__=='__main__':
    for a in sys.argv[1:]:
        k,p=a.split('=',1);im,m=cut(p);im.putalpha(m);im.save(os.environ['LOOK_WORK']+f'/hero_{k}.png')
