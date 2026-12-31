const fs=require("fs"),template=fs.readFileSync("ui.html","utf8");
fs.writeFileSync("farm-sprite-review.html",template.replace('/*APP*/',()=>fs.readFileSync('app.js','utf8')).replace('/*DATA*/',()=>fs.readFileSync('packed.txt','utf8')).replace('/*SOURCES*/',()=>fs.existsSync('source-frames.txt')?fs.readFileSync('source-frames.txt','utf8'):'{}').replace('/*MODELS*/',()=>fs.readFileSync('terrain-shapes.txt','utf8')).replace('/*SHAPES*/',()=>fs.readFileSync('shapes.txt','utf8')));
console.log("Review size",fs.statSync("farm-sprite-review.html").size);
