"""Generate original, short mono mechanical/UI cues. Run from repository root."""
import math, random, wave, struct
from pathlib import Path
RATE=22050
OUT=Path('NuclearVRMMI/Assets/NuclearShift/Resources/NuclearShiftFeedback')
OUT.mkdir(parents=True,exist_ok=True)
def render(name,duration,tones,noise=0,decay=24):
    rng=random.Random(121);samples=[];filtered=0
    for i in range(round(duration*RATE)):
        t=i/RATE;attack=min(1,t/.002);release=min(1,(duration-t)/.012)
        filtered=.7*filtered+.3*rng.uniform(-1,1)
        value=sum(amp*math.sin(2*math.pi*freq*t)*math.exp(-fall*t) for freq,amp,fall in tones)
        value+=filtered*noise*math.exp(-decay*t)
        samples.append(value*attack*release)
    peak=max(abs(x) for x in samples) or 1
    samples=[x*.62/peak for x in samples]
    with wave.open(str(OUT/(name+'.wav')),'wb') as f:
        f.setparams((1,2,RATE,len(samples),'NONE','not compressed'))
        f.writeframes(b''.join(struct.pack('<h',round(x*32767)) for x in samples))
render('Click',.09,[(840,.3,70),(180,.5,45)],.7,75)
render('Switch',.14,[(290,.5,26),(1800,.2,55)],.6,40)
render('Detent',.045,[(720,.4,95)],.65,100)
render('Insert',.23,[(180,.5,22),(530,.3,35)],.8,24)
render('Page',.19,[(1800,.08,25)],.9,16)
render('Confirm',.20,[(740,.4,17),(1110,.25,13)],.015)
render('Reject',.20,[(185,.4,15),(220,.2,18)],.04)
render('Radio',.12,[(390,.3,48),(1500,.2,65)],.8,50)
render('Pickup',.12,[(210,.6,36),(620,.15,50)],.5,45)
render('Return',.16,[(140,.7,25),(430,.15,35)],.8,40)
# Deliberately understated multi-note cues; no voices, licensed recordings or music imports.
render('Start',.36,[(440,.25,9),(660,.22,7),(880,.16,6)])
render('Complete',.65,[(523.25,.3,6),(659.25,.2,5),(783.99,.18,4)])
render('Fault',.45,[(440,.25,8),(554.37,.22,7)],.01)
render('Failure',.38,[(146.83,.3,10),(174.61,.2,8)],.025)

print('Generated',len(list(OUT.glob('*.wav'))),'original mono cues')
