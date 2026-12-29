"""logo.ico and logo.png: a dark ball with the light breaking round its edge, on a dark glass tile.

    python tools/make_icon.py [folder]      writes logo.ico and logo.png there (default: the app folder)

Needs Pillow and moderngl (the picture is drawn by a small shader).
"""
import io, os, struct, sys
import moderngl
from PIL import Image

SIZES = [16, 20, 24, 32, 40, 48, 64, 128, 256]
VERT = '#version 330\nin vec2 v; out vec2 p; void main(){ p = v; gl_Position = vec4(v, 0, 1); }'
FRAG = '''#version 330
in vec2 p; out vec4 o; uniform float S;   // p: -1..1, y up. S: icon size in pixels
#define PI 3.14159265
float sq(vec2 q){q=abs(q)/.94; return (pow(pow(q.x,5.)+pow(q.y,5.),.2)-1.)*.94;}
float h(vec2 q){return fract(sin(dot(q,vec2(127.1,311.7)))*43758.5);}
vec3 tone(vec3 c){c=max(c,0.);return (c*(2.51*c+.03))/(c*(2.43*c+.59)+.14);}
vec4 done(vec3 c,float rimk){float d=sq(p),w=1.6/ S;
 float e=exp(-pow((d+.008)/max(.0065,1.3/S),2.)),l=.5+.5*dot(normalize(p),normalize(vec2(-.5,1.)));      // light caught by the glass edge
 c+=rimk*e*(.10+1.1*pow(l,5.)+.55*pow(1.-l,6.))*vec3(.92,.93,1.);
 c=pow(tone(c),vec3(1./2.2)); c+=(h(gl_FragCoord.xy)-.5)/200.; return vec4(c,smoothstep(w,-w,d));}

void main(){vec3 c=mix(vec3(.004,.003,.010),vec3(.012,.008,.030),smoothstep(-1.,1.,p.y));
 float r=length(p),R=.56;vec2 L=normalize(vec2(.62,-.78));float f=.5+.5*dot(p/max(r,1e-3),L);   // 1 where the light breaks through
 float s=dot(p,vec2(L.y,-L.x))/R;                                                                   // along the edge
 vec3 g=mix(vec3(1.,.40,.05),vec3(1.,.05,.34),smoothstep(.05,-.55,s));g=mix(g,vec3(.36,.08,1.),smoothstep(-.45,-1.,s));
 g=mix(vec3(1.,.10,.42),vec3(.42,.12,1.),smoothstep(.10,-.75,s));g=mix(g,vec3(1.,.34,.12),smoothstep(-.05,.75,s));
 float pw=pow(f,2.2)*.96+.04, dd=r-R;
 if(dd>0.){c+=g*pw*(1.2*exp(-dd*24.)+0.3*exp(-dd*7.)+0.03*exp(-dd*3.));c+=vec3(1.,.93,.88)*1.6*pow(f,7.)*exp(-dd*46.);}
 else{vec3 n=vec3(p/R,sqrt(max(1.-r*r/(R*R),0.)));vec3 b=vec3(.006,.005,.012);
  b+=g*pw*(1.2*exp(dd*24.)+.16*exp(dd*8.));b+=vec3(1.,.94,.90)*2.*pow(f,6.)*exp(dd*52.);
  b+=vec3(.30,.26,.60)*.22*pow(max(dot(n,normalize(vec3(-.55,.75,.38))),0.),5.);b+=vec3(.8,.8,1.)*.55*exp(dd*70.)*pow(1.-f,5.);c=b;}
 o=done(c,.30);}
'''
ctx = moderngl.create_standalone_context(require=330)

def render(n):
    big = max(n * 4, 512) // n * n
    prog = ctx.program(vertex_shader=VERT, fragment_shader=FRAG)
    prog['S'] = float(big)
    quad = ctx.vertex_array(prog, [(ctx.buffer(struct.pack('8f', -1, -1, 1, -1, -1, 1, 1, 1)), '2f', 'v')])
    fbo = ctx.simple_framebuffer((big, big), 4)
    fbo.use()
    fbo.clear()
    quad.render(moderngl.TRIANGLE_STRIP)
    im = Image.frombytes('RGBA', (big, big), fbo.read(components=4)).transpose(Image.FLIP_TOP_BOTTOM)
    return im.convert('RGBa').resize((n, n), Image.LANCZOS).convert('RGBA')

def png(im):
    b = io.BytesIO()
    im.save(b, 'PNG')
    return b.getvalue()

def dib(im):   # the plain format old parts of Windows read for the small sizes
    w, h = im.size
    mask = b'\0' * (((w + 31) // 32) * 4 * h)
    return struct.pack('<IiiHHIIiiII', 40, w, h * 2, 1, 32, 0, w * h * 4 + len(mask), 0, 0, 0, 0) + im.transpose(Image.FLIP_TOP_BOTTOM).tobytes('raw', 'BGRA') + mask

def main():
    root = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(os.path.abspath(__file__)), '..')
    sizes = SIZES
    data = [png(render(s)) if s == 256 else dib(render(s)) for s in sizes]
    off = 6 + 16 * len(sizes)
    head = struct.pack('<HHH', 0, 1, len(sizes))
    for s, d in zip(sizes, data):
        head += struct.pack('<BBBBHHII', s % 256, s % 256, 0, 0, 1, 32, len(d), off)
        off += len(d)
    open(os.path.join(root, 'logo.ico'), 'wb').write(head + b''.join(data))
    open(os.path.join(root, 'logo.png'), 'wb').write(png(render(512)))
    print('logo written')

if __name__ == '__main__':
    main()
