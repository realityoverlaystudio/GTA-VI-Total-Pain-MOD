"""Game-sized artwork for the Total Pain panel. All geometry is in 1080p units."""
from functools import lru_cache
import math
import random

from PIL import Image, ImageDraw, ImageFont

W, BANNER, STEP, FOOT = 456, 98, 42, 44
INK = (24, 21, 33)
WHITE = (253, 251, 249)
PINK = (255, 131, 167)
DIM = (190, 186, 200)
FACES = {
    'title': ('impact.ttf', 'ariblk.ttf', 'segoeuib.ttf'),
    'row': ('ARIALNB.TTF', 'FRAMDCN.TTF', 'arialbd.ttf', 'segoeuib.ttf'),
    'text': ('seguisb.ttf', 'segoeuib.ttf', 'arialbd.ttf'),
    'num': ('bahnschrift.ttf', 'seguisb.ttf', 'arialbd.ttf'),
}


@lru_cache(maxsize=64)
def face(style, px):
    for name in FACES[style]:
        try:
            return ImageFont.truetype(name, px)
        except OSError:
            pass
    return ImageFont.load_default(size=px)


def panel_width(view):
    w, h = view or (1920, 1080)
    # Keep one width across pages. Allow more of a small window for readability.
    return max(1, round(min(w*.74, h*.68, W*max(.81, h/1080))))


class Canvas:
    def __init__(self, width, height):
        self.s = width/W
        self.img = Image.new("RGBA", (width, max(1, self.p(height))))
        self.d = ImageDraw.Draw(self.img)

    def p(self, x):
        return round(x*self.s)

    def box(self, x, y, w, h, color):
        self.d.rectangle((self.p(x), self.p(y), max(self.p(x), self.p(x+w)-1),
                          max(self.p(y), self.p(y+h)-1)), fill=color)

    def poly(self, pts, color):
        self.d.polygon([(self.p(x),self.p(y)) for x,y in pts], fill=color)

    def circle(self, x, y, r, color):
        self.d.ellipse((self.p(x-r), self.p(y-r), self.p(x+r), self.p(y+r)), fill=color)

    def text(self, x, y, label, size, color=WHITE, style='row', align='l', limit=None):
        # Centre on the drawn ink, not the font's descender box.
        px = max(1, self.p(size))
        font = face(style, px)
        if limit and font.getlength(label) > self.p(limit):
            px = max(1, int(px*self.p(limit)/font.getlength(label)))
            font = face(style, px)
        l,t,r,b = font.getbbox(label)
        dx = {'l': l, 'r': r, 'm': (l+r)/2}[align]
        self.d.text((round(self.p(x)-dx), round(self.p(y)-(t+b)/2)), label, fill=color, font=font)

    def chevron(self, x, y, sign, color, size=6):
        self.poly([(x+sign*a*size,y+b*size) for a,b in
                   [(-.68,-1),(-.04,-1),(.89,0),(-.04,1),(-.68,1),(.22,0)]], color)

    def pad(self, x, y, directions):
        for i,k in enumerate('urdl'):
            c, s = [(1,0),(0,1),(-1,0),(0,-1)][i]
            pts = [(x+dx*c-dy*s,y+dx*s+dy*c)
                   for dx,dy in [(-3.2,-10),(3.2,-10),(3.2,-5),(0,-1.45),(-3.2,-5)]]
            self.poly(pts, WHITE if k in directions else (107,102,120))


def palm(c, x, y, h, lean, seed, color):
    # Tapered, bowed trunk. Individual pinnae hang below each frond.
    rng = random.Random(seed)
    top = x+lean*h
    def trunk(t, edge):
        return (x+lean*h*(t*.32+.68*t*t)+edge*h*(.034-.021*t), y-h*t)
    c.poly([trunk(i/12,-1) for i in range(13)]+[trunk(i/12,1) for i in range(12,-1,-1)], color)
    for dx,dy,bow in [(-.27,.31,.15),(.22,.37,.19),(-.46,.12,.17),(.45,.11,.14),
                      (-.45,-.12,.12),(.39,-.21,.10),(-.21,-.31,.07),(.09,-.34,.04),
                      (-.14,.28,.09),(.32,.23,.17)]:
        dx *= rng.uniform(.86,1.1)
        def point(t):
            return (top+h*dx*t, y-h+h*(dy*t-4*bow*t*(1-t)))
        for j in range(18):
            t=j/18
            a,b=point(t)
            u,v=point((j+1)/18)
            w=.024*h*(1-t)
            c.poly([(a,b-w),(u,v-w*.9),(u,v+w*.9),(a,b+w)],color)
            fall=h*(.04+.095*math.sin(math.pi*t))*rng.uniform(.55,1.05)
            c.poly([(a,b),(u,v), (u+(u-a)*1.5,v+fall*.65),
                    (u+(u-a)*rng.uniform(1,2.4),v+fall)],color)


def painkillers(c, x, y):
    """Upright bottle. The cap, neck and label follow the 82 x 85 HUD reference."""
    scale = .60
    edge = (35, 22, 44)
    def rect(l, t, r, b, ink, radius=0):
        box = (c.p(x+(l-40)*scale), c.p(y+(t-43)*scale),
               c.p(x+(r-40)*scale), c.p(y+(b-43)*scale))
        c.d.rounded_rectangle(box, radius=c.p(radius*scale), fill=ink)

    # Offset shadow matches the lettering. Keep a single continuous outline.
    for offset in (2, 0):
        rect(23+offset,5+offset,57+offset,30+offset,edge,5)
        rect(18+offset,22+offset,62+offset,81+offset,edge,8)
    rect(27,14,53,28,(170,164,183))
    rect(28,19,49,26,(235,232,231))
    rect(25,8,55,18,(201,67,13),3)
    rect(25,8,51,16,(255,129,20),2)
    rect(27,8,48,10,(255,184,76),1)
    for i in range(29,51,5):
        rect(i,11,i+1,15,(230,91,16))
    rect(21,24,59,78,(180,172,192),6)
    rect(21,24,55,75,(233,229,234),5)
    rect(24,25,48,74,WHITE,4)
    rect(23,39,56,71,(231,227,233),1)
    rect(23,39,51,71,WHITE,1)
    red = (222,33,51)
    rect(29,44,49,51,red)
    rect(35.5,37.5,42.5,57.5,red)
    rect(28,62,49,64,(176,166,181))
    rect(28,67,43,68,(190,182,197))


@lru_cache(maxsize=4)
def banner(width):
    c=Canvas(width,BANNER)
    top, mid, bottom = (75,53,113), (238,91,143), (255,166,109)
    for y in range(c.img.height):
        f=y/c.img.height
        a,b,v=(top,mid,f/.58) if f<.58 else (mid,bottom,(f-.58)/.42)
        c.d.line((0,y,width,y),fill=tuple(round(i+(j-i)*v) for i,j in zip(a,b)))
    c.circle(347,65,41,(255,222,159))
    for j in range(5):
        c.box(305,54+j*7,84,1.4+j*.48,(255,135,125))
    # Waterfront silhouette against the last strip of daylight.
    rng=random.Random(82)
    for layer,color in [(0,(121,56,95)),(1,(55,38,73))]:
        for x in range(219,460,9):
            h=rng.uniform(6,23) + (12 if 264<x<314 else 0) - 6*layer
            c.box(x,98-h,10,h,color)
            if rng.random()<.36:
                c.box(x+3,94-h,4,5,color)
                c.box(x+5,84-h,1,13,color)
    palm(c,261,103,36,.12,4,(56,33,65))
    palm(c,441,109,66,-.16,7,(55,34,65))
    palm(c,378,108,83,.15,9,(31,23,47))
    # Slanted title over the dark edge of the sky.
    shade=Image.new('RGBA',c.img.size,(25,18,47,0))
    alpha=Image.new('L',(width,1))
    alpha.putdata([round(199*max(0,min(1,(.68-x/width)*2.1))) for x in range(width)])
    shade.putalpha(alpha.resize(c.img.size))
    c.img.alpha_composite(shade)
    title=Image.new('RGBA',c.img.size)
    d=ImageDraw.Draw(title)
    f=face('title',c.p(55))
    text='TOTAL PAIN'
    l,t,r,b=f.getbbox(text)
    for offset,fill in [(3,(31,18,47)),(0,WHITE)]:
        d.text((c.p(18+offset)-l,c.p(15+offset)-t),text,font=f,fill=fill)
    factor=min(1., c.p(232)/max(1,r-l))
    title=title.transform(title.size,Image.Transform.AFFINE,
                          (1/factor,.135,-c.p(8),0,1,0),Image.Resampling.BICUBIC)
    c.img.alpha_composite(title)
    painkillers(c,291,36)
    return c.img


def header(c, label):
    c.img.paste(banner(c.img.width))
    f=face('row',c.p(16))
    width=f.getlength(label)/c.s+22
    c.poly([(18,66),(18+width,66),(14+width,89),(14,89)],WHITE)
    c.text(26,77.5,label,16,INK)
    for i,ink in enumerate((PINK,(32,24,46))):
        x=21+width+i*8
        c.poly([(x,66),(x+6,66),(x+2,89),(x-4,89)],ink)


def selected_strip(c, y):
    c.box(0,y,W,STEP,WHITE)
    c.poly([(0,y),(9,y),(3,y+STEP),(0,y+STEP)],(245,79,128))
    c.poly([(W-54,y),(W,y),(W,y+STEP),(W-61,y+STEP)],(241,235,240))


def keycap(c, x, y, label, width=None):
    f = face('text', c.p(12))
    w = width if width is not None else max(24, f.getlength(label) / c.s + 14)
    h = 20
    c.d.rounded_rectangle(
        (c.p(x - w / 2), c.p(y - h / 2), c.p(x + w / 2), c.p(y + h / 2)),
        radius=c.p(4),
        fill=(56, 52, 72, 255),
        outline=(158, 152, 174, 255),
        width=max(1, round(c.p(1.2))),
    )
    c.text(x, y, label, 12, WHITE, 'text', 'm')


def footer(c,y,verb,action,back,input_mode='pad'):
    c.box(0,y,W,FOOT,(19,17,29,249))
    c.box(0,y,W,1,(100,94,112))
    y+=22
    if input_mode == 'kbm':
        keycap(c, 34, y, 'UP/DN', 44)
        c.text(63, y, 'Select', 16, WHITE, 'text')
        act_label = 'ENTER' if action == 'r' else 'L / R'
        keycap(c, 194, y, act_label, 48 if action == 'r' else 40)
        c.text(226, y, verb, 16, WHITE, 'text')
        keycap(c, 368, y, 'BKSP', 44)
        c.text(396, y, back, 16, WHITE, 'text')
        return
    c.pad(31,y,'ud')
    c.text(50,y,'Select',16,WHITE,'text')
    c.pad(187,y,action)
    c.text(206,y,verb,16,WHITE,'text')
    c.circle(374,y,11,(8,8,14))
    c.circle(374,y,9.5,(205,60,78))
    c.text(374,y,'B',14,WHITE,'text','m')
    c.text(392,y,back,16,WHITE,'text')


def render_guide(settings, view, input_mode='pad'):
    rows = settings.rows(input_mode)
    w, block = panel_width(view), 96
    h = BANNER + 3*block + FOOT
    c = Canvas(w*2,h)
    page = settings.row//3
    header(c, 'GUIDE & CONTROLS     %d / %d' % (page+1,(len(rows)+2)//3))
    for pos,(section,title,tip) in enumerate(rows[3*page:3*page+3]):
        y = BANNER+pos*block
        on = pos==settings.row%3
        c.box(0,y,W,block, (50,40,59,248) if on else (29,26,41,244))
        c.box(17,y,W-34,1,(85,79,97,228))
        if on:
            c.box(0,y,4,block,PINK)
        c.text(20,y+20,title.upper(),21,WHITE,limit=265)
        c.text(W-19,y+20,section.upper(),15,PINK,'row','r',135)
        lines=['']
        for word in tip.split():
            trial=(lines[-1]+' '+word).strip()
            if c.d.textlength(trial,font=face('text',c.p(16)))>c.p(W-42):
                lines.append(word)
            else:
                lines[-1]=trial
        for i,line in enumerate(lines):
            c.text(20,y+43+i*20,line,16,WHITE if on else DIM,'text',limit=W-40)
    footer(c,h-FOOT,'Page','lr','Back',input_mode=input_mode)
    return c.img.resize((w,max(1,round(w*h/W))),Image.Resampling.LANCZOS)


def render_menu(settings, values, note='', view=None, input_mode='pad'):
    if settings.page=='guide':
        return render_guide(settings,view,input_mode=input_mode)
    rows=settings.rows(input_mode)
    page=settings.page
    w=panel_width(view)
    h=BANNER+STEP*len(rows)+FOOT
    giving=page=='weapons'
    caution=giving and settings.row<2
    msg=note or ('May replace other pistols if holsters are full.' if caution else '')
    if giving or msg: h+=34
    c=Canvas(w*2,h)
    header(c,{'home':'MULTI-DIRECTIONAL DIVING','camera':'DIVE CAMERA','weapons':'GIVE WEAPONS'}[page])
    for i,(label,val) in enumerate(zip(rows,values)):
        y=BANNER+i*STEP
        on=i==settings.row
        mute=not settings.values['enabled'] and (page=='camera' or (page=='home' and i>0 and val is not None))
        if on:
            selected_strip(c,y)
        else:
            c.box(0,y,W,STEP,(31,28,44,232))
            if i and i!=settings.row+1:
                c.box(17,y,W-34,1,(85,79,97,228))
        tone=((104,100,111) if on else (147,141,158)) if mute else (INK if on else WHITE)
        cy=y+STEP*.5
        c.text(21,cy,label.upper(),22,tone,limit=220)
        if val is None:
            c.chevron(W-27,cy,1,tone,7)
        elif giving:
            c.text(W-51,cy,val,19,tone if on else DIM,'row','r')
            c.chevron(W-27,cy,1,tone)
        else:
            area=172 if page=='camera' else 78
            x=W-27-area/2
            if on and not mute:
                c.chevron(W-34-area,cy,-1,tone,5)
                c.chevron(W-18,cy,1,tone,5)
            c.text(x,cy,val,20,tone if on or mute else (PINK if val=='ON' else DIM),
                   'row','m',area)
    y=BANNER+STEP*len(rows)
    if giving or msg:
        c.box(0,y,W,34,(43,37,55,244))
        c.text(18,y+17,msg or 'Adds the selected item to your wheel.',16,WHITE,'text',limit=W-36)
        y+=34
    sub=page=='home' and values[settings.row] is None
    footer(c,y,'Give' if giving else 'Open' if sub else 'Adjust',
           'r' if giving or sub else 'lr','Close' if page=='home' else 'Back',
           input_mode=input_mode)
    return c.img.resize((w,max(1,round(w*h/W))),Image.Resampling.LANCZOS)


def render_ready_toast(view=None, input_mode='kbm', enabled=False):
    """Compact in-game toast shown briefly once Total Pain finishes loading."""
    w = max(1, round(panel_width(view) * 0.94))
    h = 74
    c = Canvas(w * 2, h)
    c.box(0, 0, W, h, (24, 21, 33, 240))
    c.box(0, 0, 5, h, PINK)
    c.box(5, 0, W - 5, 1, (95, 88, 110, 210))
    c.box(5, h - 1, W - 5, 1, (95, 88, 110, 210))
    c.box(W - 1, 0, 1, h, (95, 88, 110, 210))
    painkillers(c, 35, 37)
    c.text(65, 24, 'TOTAL PAIN', 24, WHITE, 'title')
    c.text(W - 18, 24, 'READY   /   MODE ' + ('ON' if enabled else 'OFF'),
           18, PINK, 'row', 'r', limit=204)
    if input_mode == 'kbm':
        sub = 'Press F3 for the menu' if enabled else 'Press F3, then turn on Enable Mode'
    else:
        sub = 'Hold L1 / LB and click both sticks for the menu'
    c.text(65, 52, sub, 17, WHITE, 'text', limit=W - 80)
    return c.img.resize((w, max(1, round(w * h / W))), Image.Resampling.LANCZOS)
