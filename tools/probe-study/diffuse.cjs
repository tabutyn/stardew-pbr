// Node, no dependencies. Run with no arguments for an analytic comparison,
// or supply a directory of merged L0 cube*.bin dumps (six RGB32F
// faces per probe, east, west, south, north, up, down, little endian).
// All methods use the same rays, normalized for uniform illumination.
// This measures angular reconstruction only. No visibility or runtime claim.
const fs = require('node:fs');
const path = require('node:path');

const dot = (a, b) => a[0]*b[0]+a[1]*b[1]+a[2]*b[2];
function directions(size) {
    const rays = [];
    for (let face=0; face<6; face++)
    for (let j=0; j<size; j++)
    for (let i=0; i<size; i++) {
        const x=(2*i+1)/size-1, y=(2*j+1)/size-1;
        const p=[[1,x,-y],[-1,-x,-y],[-x,1,-y],[x,-1,-y],[x,-y,1],[x,y,-1]][face];
        const s=1/Math.hypot(...p);
        rays.push({d:p.map(v=>v*s), w:s**3});
    }
    return rays;
}
const axes=directions(1).map(r=>r.d);
const sphere=Array.from({length:256}, (_,i)=>{
    const z=(2*i+1)/256-1, r=Math.sqrt(1-z*z), a=i*Math.PI*(3-Math.sqrt(5));
    return [r*Math.cos(a), r*Math.sin(a), z];
});
function evaluate(sets,normals) {
    const sq=[0,0,0,0], dark=[0,0,0,0];
    let scale=0, peak=0;
    for(const samples of sets) {
        const sum=samples.reduce((s,r)=>s+r.w,0);
        function convolve(n) {
            let total=0, exact=0, linear=0, quad=0;
            for(const {d,w,l} of samples) {
                const x=dot(n,d), k=w*Math.max(0,x);
                total+=k;
                exact+=k*l;
                // Zonal expansion of max(0,cos(theta)) through degree two.
                // Evaluate the kernel directly to avoid basis conventions.
                linear+=l*w*(.25+.5*x);
                quad+=l*w*(5/16)*(.5*(3*x*x-1));
            }
            return [exact/total,4*linear/sum,4*(linear+quad)/sum];
        }
        const a=axes.map(n=>convolve(n)[0]);
        // Preserve the six axial integrals and add only the missing xy,
        // yz, zx terms of the quadratic. 4 * (5/16) * 3 = 15/4.
        const mixed=[0,1,2].map(i=>3.75*samples.reduce((s,{d,w,l})=>
            s+l*w*d[i]*d[(i+1)%3],0)/sum);
        for(const n of normals) {
            const [reference,sh4,sh9]=convolve(n);
            // Same even and odd reconstruction as gatherSurface in VolumeShader.
            let six=0;
            for(let i=0;i<3;i++) {
                const x=n[i], plus=a[2*i], minus=a[2*i+1];
                six+=.5*(x*x*(plus+minus)+x*(plus-minus));
            }
            scale+=reference**2;
            peak=Math.max(peak, reference);
            const hybrid=six+mixed.reduce((s,v,i)=>s+v*n[i]*n[(i+1)%3],0);
            [six,sh4,sh9,hybrid].forEach((v,i)=>{
                const delta=Math.max(0,v)-reference;
                sq[i]+=delta*delta;
                if(reference===0)dark[i]=Math.max(dark[i],delta);
            });
        }
    }
    if(!(scale>0))throw Error('No light in sample');
    return {relativeRmsPct:sq.map(x=>+(100*Math.sqrt(x/scale)).toFixed(3)),
            maxFalseLightPct:dark.map(x=>+(100*x/peak).toFixed(3))};
}
const report={methods:['six hemispheres','SH4','SH9','six + mixed']};
if(process.argv[2]) {
    const dir=process.argv[2], sets=[];
    for(const file of fs.readdirSync(dir).filter(f=>/^cube\d+\.bin$/.test(f))) {
        const b=fs.readFileSync(path.join(dir,file));
        const size=Math.sqrt(b.length/72);
        if(!Number.isInteger(size))throw Error('Expected 6 square RGB32F faces');
        const rays=directions(size);
        rays.forEach((r,i)=>{
            r.l=.2126*b.readFloatLE(12*i)+.7152*b.readFloatLE(12*i+4)+.0722*b.readFloatLE(12*i+8);
            if(!Number.isFinite(r.l))throw Error('Non-finite radiance');
        });
        sets.push(rays);
    }
    report.count=sets.length;
    report.offAxis=evaluate(sets,sphere);
    report.axial=evaluate(sets,axes);
}
const paint=f=>directions(32).map(r=>({...r,l:f(...r.d)}));
report.flat=evaluate([paint(()=>1)],sphere);
report.sky=evaluate([paint((x,y,z)=>Math.max(0,z))],sphere);
report.diagonalOpening=evaluate([paint((x,y,z)=>+(x+y+z>1.71))],sphere);
console.log(JSON.stringify(report,null,2));
