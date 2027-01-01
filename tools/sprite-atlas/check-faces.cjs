const assert = require('node:assert/strict');
const {stencilFaces, faceKey, nearestLine} = require('./faces.js');

const draw = paths => stencilFaces(32, 16, paths.map(points => ({shape: 'Line', points})));
const strokes = [[4,2,28,2], [4,14,28,14], [4,2,4,14], [28,14,28,2]];
const open = draw(strokes.slice(0,3));
assert.equal(open.count, 1);
const closed = draw(strokes);
assert.equal(closed.count, 2);
assert.equal(faceKey(closed.pick(6,6)), faceKey(closed.pick(26,6)));
assert.notEqual(faceKey(closed.pick(6,6)), faceKey(closed.pick(1,1)));
const reverse = draw([...[...strokes].reverse().map(([a,b,c,d]) => [c,d,a,b]), ...strokes]);
assert.equal(faceKey(reverse.pick(6,6)), faceKey(closed.pick(6,6)));
assert.equal(reverse.count, 2);
assert.equal(draw([...strokes,[4,6,7,6]]).count, 2);
assert.equal(draw([[0,8,32,8],[16,8,16,16]]).count, 3);
const cross = draw([[0,8,32,8],[16,0,16,16]]);
assert.equal(cross.count, 4);
assert.equal(new Set([[1,1],[1,9],[20,1],[20,9]].map(p=>faceKey(cross.pick(...p)))).size, 4);
const inset = draw([[1.5,14.5,14.5,14.5],[1.5,14.5,1.5,1.5],[1.5,1.5,14.5,1.5],
    [14.5,1.5,14.5,14.5],[9.5,8.5,9.5,8.5]]);
assert.equal(inset.count, 2);
assert.equal(faceKey(inset.pick(4,4)), faceKey([14.5,14.5,14.5,1.5,1.5,1.5,1.5,14.5]));
const nested = draw([...strokes,[6,4,20,4,20,10,6,10,6,4]]);
assert.equal(nested.count, 3);
const ring = nested.pick(5,5);
assert.equal(faceKey(ring).split('|').length, 8);
assert.equal(faceKey(nested.pick(8,8)).split('|').length, 4);
assert.equal(faceKey([...ring.slice(2),...ring.slice(0,2)]), faceKey(ring));
const candidates = [
    {shape:'Polygon', points:[4,2,28,2,28,14,4,14]},
    {shape:'Line', points:[4,2,28,2]},
    {shape:'Line', points:[9.5,8.5,9.5,8.5]}
];
assert.equal(nearestLine(candidates, 10, 2.2, .5), 1);
assert.equal(nearestLine(candidates, 4, 8, .5), 0);
assert.equal(nearestLine(candidates, 9.5, 8.5, .5), 2);
assert.equal(nearestLine(candidates, 8, 10, .5), -1);
console.log('PASS multi-stroke faces, crossings, T junctions, duplicate strokes, half-pixels and holes');
