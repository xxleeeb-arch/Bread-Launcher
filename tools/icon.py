"""Generate all brand sizes from one pixel grid. Requires Pillow."""
from PIL import Image
from pathlib import Path
out=Path(__file__).resolve().parents[1]/"web"
grid=[
"................",
"................",
".........#####..",
".......##ywwyy#.",
".....##yoyywwyo#",
"...##ywwoyyyyyc#",
"..#yyywwwyyoooc#",
".#yyoyyyyyyoocc#",
"#ywwoyyyoooccc#.",
"#yywwyoooccc##..",
"#yyyyyoocc##....",
"#oyyyooc##......",
".#oocc##........",
"..####..........",
"................",
"................"]
ink=dict(zip("#ywoc",["#48251d","#ffbf49","#ffefa4","#ec8731","#af4e22"]))
icon=Image.new("RGBA",(16,16))
svg='<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 16 16" shape-rendering="crispEdges">'
for y,row in enumerate(grid):
    for x,c in enumerate(row):
        if c in ink:
            icon.putpixel((x,y),tuple(bytes.fromhex(ink[c][1:]))+(255,))
            svg+=f'<path fill="{ink[c]}" d="M{x} {y}h1v1h-1z"/>'
(out/"bread.svg").write_text(svg+"</svg>")
sizes=[(i,i) for i in [16,24,32,48,64,96,128,256]]
layers=[icon.resize(size,Image.Resampling.NEAREST) for size in sizes]
layers[-1].save(out/"bread.png")
layers[-1].save(out/"bread.ico",sizes=sizes,append_images=layers[:-1])
