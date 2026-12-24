// Miguel Rodríguez Gallego
namespace LogicSim.HomeComputer
{
    /// <summary>
    ///     The programs that come with the machine, in its own assembly language. The two games share a routine
    ///     that paints a cell of a 32×24 board, each cell two pixels square
    /// </summary>
    public static class Programs
    {
        public readonly struct Program
        {
            public readonly string Name, Description, Source;
            public Program(string name, string description, string source)
            {
                Name = name;
                Description = description;
                Source = source;
            }
        }

        const string Common = @"PICTURE = 0xE00
KEYS = 0xFF0
TIMER = 0xFF1
";

        const string Cell = @"
; paint cell R1 (row*32 + column) with the nibble R2
draw:   DOWN R3, R1, 5
        UP R3, R3, 4        ; row * 16 words
        LET R4, 31
        BOTH R4, R1, R4     ; column
        DOWN R5, R4, 2
        SUM R3, R3, R5
        LET R5, PICTURE
        SUM R3, R3, R5      ; the word it lives in
        LET R5, 3
        BOTH R4, R4, R5
        UP R4, R4, 2        ; its place in the word
        UP R2, R2, R4
        LET R5, 15
        UP R5, R5, R4
        FETCH R4, [R3]
        EITHER R4, R4, R5
        DIFFER R4, R4, R5
        EITHER R4, R4, R2
        KEEP R4, [R3]
        FETCH R4, [R3+8]    ; the second row of pixels
        EITHER R4, R4, R5
        DIFFER R4, R4, R5
        EITHER R4, R4, R2
        KEEP R4, [R3+8]
        BACK
";

        public const string Serpent = @"; Serpent. It plays by itself until a key is held
" + Common + @"GRID = 0x800          ; 32 x 24: 0 empty, 1 body, 2 food
RING = 0xB00          ; the body's cells, tail to head, up to the picture
STEP = 6              ; sixtieths of a second a move
X = 0
Y = 1
DIR = 2               ; 0 up, 1 down, 2 left, 3 right
HEAD = 4
TAIL = 5
MANUAL = 6
SEED = 7
LAST = 8
DEATHS = 9
SCORE = 10
LINK = 11
NEW = 12
NX = 15
NY = 16
FX = 17
FY = 18
PILOTLINK = 19
TRYLINK = 20
MOVED = 21
FOODLINK = 22

        LET R6, vars
        LET R0, 0
        LET R1, 0xACE1
        KEEP R1, [R6+SEED]

restart:
        LET R1, PICTURE
        LET R2, 384
wipe:   KEEP R0, [R1]
        SUM R1, R1, 1
        TAKE R2, R2, 1
        GOOTHER wipe
        LET R1, GRID
        LET R2, 768
empty:  KEEP R0, [R1]
        SUM R1, R1, 1
        TAKE R2, R2, 1
        GOOTHER empty
        KEEP R0, [R6+SCORE]
        KEEP R0, [R6+MANUAL]
        LET R1, 3
        KEEP R1, [R6+DIR]
        KEEP R1, [R6+MOVED]
        LET R1, 10
        KEEP R1, [R6+X]
        LET R1, 12
        KEEP R1, [R6+Y]
        LET R1, RING
        KEEP R1, [R6+HEAD]
        KEEP R1, [R6+TAIL]
        LET R1, 390         ; five cells, from column 6 of row 12
body:   KEEP R1, [R6+NEW]
        VISIT push
        FETCH R1, [R6+NEW]
        SUM R1, R1, 1
        LET R2, 395
        WEIGH R1, R2
        GOOTHER body
        VISIT food

main:   VISIT keys
        LET R1, TIMER
        FETCH R1, [R1]
        FETCH R2, [R6+LAST]
        TAKE R1, R1, R2
        WEIGH R1, STEP
        GOUNDER main
        LET R1, TIMER
        FETCH R1, [R1]
        KEEP R1, [R6+LAST]
        FETCH R1, [R6+MANUAL]
        WEIGH R1, 0
        GOOTHER move
        VISIT pilot
move:   FETCH R1, [R6+DIR]
        KEEP R1, [R6+MOVED]
        VISIT ahead
        WEIGH R2, -1
        GOSAME die          ; off the board
        KEEP R2, [R6+NEW]
        FETCH R3, [R6+NX]
        KEEP R3, [R6+X]
        FETCH R3, [R6+NY]
        KEEP R3, [R6+Y]
        LET R3, GRID
        SUM R3, R3, R2
        FETCH R4, [R3]
        WEIGH R4, 2
        GOSAME eat
        FETCH R5, [R6+TAIL] ; the tail moves out of the way first
        FETCH R1, [R5]
        SUM R5, R5, 1
        LET R4, PICTURE
        WEIGH R5, R4
        GOOTHER kept
        LET R5, RING
kept:   KEEP R5, [R6+TAIL]
        LET R3, GRID
        SUM R3, R3, R1
        KEEP R0, [R3]
        LET R2, 0
        VISIT draw
        FETCH R2, [R6+NEW]
        LET R3, GRID
        SUM R3, R3, R2
        FETCH R4, [R3]
        WEIGH R4, 1
        GOSAME die          ; it has bitten itself
        VISIT push
        GO main
eat:    FETCH R1, [R6+SCORE]
        SUM R1, R1, 1
        KEEP R1, [R6+SCORE]
        VISIT push
        VISIT food
        GO main

die:    FETCH R1, [R6+DEATHS]
        SUM R1, R1, 1
        KEEP R1, [R6+DEATHS]
        LET R1, TIMER
        FETCH R2, [R1]
mourn:  FETCH R3, [R1]
        TAKE R3, R3, R2
        LET R4, 60
        WEIGH R3, R4
        GOUNDER mourn
        GO restart

; the cell NEW becomes the head
push:   KEEP R7, [R6+LINK]
        FETCH R1, [R6+NEW]
        LET R3, GRID
        SUM R3, R3, R1
        LET R4, 1
        KEEP R4, [R3]
        FETCH R5, [R6+HEAD]
        KEEP R1, [R5]
        SUM R5, R5, 1
        LET R4, PICTURE
        WEIGH R5, R4
        GOOTHER stored
        LET R5, RING
stored: KEEP R5, [R6+HEAD]
        LET R2, 15
        VISIT draw
        FETCH R7, [R6+LINK]
        BACK

food:   KEEP R7, [R6+FOODLINK]
random: FETCH R1, [R6+SEED]   ; a xorshift generator
        UP R2, R1, 7
        DIFFER R1, R1, R2
        DOWN R2, R1, 9
        DIFFER R1, R1, R2
        UP R2, R1, 8
        DIFFER R1, R1, R2
        KEEP R1, [R6+SEED]
        LET R2, 1023
        BOTH R1, R1, R2
        LET R2, 768
        WEIGH R1, R2
        GONOTUNDER random
        LET R2, GRID
        SUM R2, R2, R1
        FETCH R3, [R2]
        WEIGH R3, 0
        GOOTHER random
        LET R3, 2
        KEEP R3, [R2]
        LET R3, 31
        BOTH R3, R1, R3
        KEEP R3, [R6+FX]
        DOWN R3, R1, 5
        KEEP R3, [R6+FY]
        LET R2, 10
        VISIT draw
        FETCH R7, [R6+FOODLINK]
        BACK

; where direction R1 leads: R2 is the cell, or -1 off the board
ahead:  FETCH R3, [R6+X]
        FETCH R4, [R6+Y]
        WEIGH R1, 0
        GOOTHER notup
        TAKE R4, R4, 1
        GO there
notup:  WEIGH R1, 1
        GOOTHER notdown
        SUM R4, R4, 1
        GO there
notdown: WEIGH R1, 2
        GOOTHER right
        TAKE R3, R3, 1
        GO there
right:  SUM R3, R3, 1
there:  KEEP R3, [R6+NX]
        KEEP R4, [R6+NY]
        LET R2, 32
        WEIGH R3, R2
        GONOTUNDER off
        LET R2, 24
        WEIGH R4, R2
        GONOTUNDER off
        UP R2, R4, 5
        SUM R2, R2, R3
        BACK
off:    LET R2, 0
        TAKE R2, R2, 1
        BACK

keys:   LET R1, KEYS
        FETCH R1, [R1]
        WEIGH R1, 0
        GOSAME unheld
        LET R2, 1
        KEEP R2, [R6+MANUAL]
        LET R3, 0
        BOTH R4, R1, R2
        GOOTHER turn
        LET R3, 1
        LET R2, 2
        BOTH R4, R1, R2
        GOOTHER turn
        LET R3, 2
        LET R2, 4
        BOTH R4, R1, R2
        GOOTHER turn
        LET R3, 3
        LET R2, 8
        BOTH R4, R1, R2
        GOSAME unheld
turn:   FETCH R2, [R6+MOVED]
        LET R4, 1
        DIFFER R2, R2, R4   ; the way back
        WEIGH R3, R2
        GOSAME unheld
        KEEP R3, [R6+DIR]
unheld: BACK

; towards the food if that way is free, else any way that is
pilot:  KEEP R7, [R6+PILOTLINK]
        FETCH R1, [R6+FX]
        FETCH R2, [R6+X]
        WEIGH R2, R1
        GOSAME vertical
        LET R1, 3
        GOUNDER across
        LET R1, 2
across: VISIT try
vertical: FETCH R1, [R6+FY]
        FETCH R2, [R6+Y]
        WEIGH R2, R1
        GOSAME straight
        LET R1, 1
        GOUNDER upright
        LET R1, 0
upright: VISIT try
straight: FETCH R1, [R6+DIR]
        VISIT try
        LET R1, 0
        VISIT try
        LET R1, 1
        VISIT try
        LET R1, 2
        VISIT try
        LET R1, 3
        VISIT try
chosen: FETCH R7, [R6+PILOTLINK]
        BACK
try:    KEEP R7, [R6+TRYLINK]
        FETCH R2, [R6+DIR]
        LET R3, 1
        DIFFER R2, R2, R3
        WEIGH R1, R2
        GOSAME no
        VISIT ahead
        WEIGH R2, -1
        GOSAME no
        LET R3, GRID
        SUM R3, R3, R2
        FETCH R3, [R3]
        WEIGH R3, 1
        GOSAME no
        KEEP R1, [R6+DIR]
        GO chosen
no:     FETCH R7, [R6+TRYLINK]
        BACK
" + Cell + @"
vars:   .space 24
";

        public const string Rally = @"; Rally: a paddle, a ball and four rows of bricks
" + Common + @"BRICKS = 0xA00        ; 32 flags, eight a row
STEP = 3
BX = 0
BY = 1
DX = 2
DY = 3
PX = 4                ; left cell of the paddle, six cells wide
MANUAL = 5
LAST = 6
MISSES = 7
SCORE = 8
LEFT = 9
LIVES = 10
LINK = 11
AIM = 12
SEED = 13
WAS = 14

        LET R6, vars
        LET R0, 0
        LET R1, 0x1D2B
        KEEP R1, [R6+SEED]

newgame:
        LET R1, PICTURE
        LET R2, 384
wipe:   KEEP R0, [R1]
        SUM R1, R1, 1
        TAKE R2, R2, 1
        GOOTHER wipe
        KEEP R0, [R6+SCORE]
        KEEP R0, [R6+MANUAL]
        LET R1, 3
        KEEP R1, [R6+LIVES]
        KEEP R1, [R6+AIM]

wall:   LET R1, 32
        KEEP R1, [R6+LEFT]
        LET R1, 0           ; brick number
build:  LET R2, BRICKS
        SUM R2, R2, R1
        LET R3, 1
        KEEP R3, [R2]
        VISIT place         ; R2 = its word in the picture
        DOWN R3, R1, 3
        LET R4, shades
        SUM R4, R4, R3
        FETCH R4, [R4]
        KEEP R4, [R2]
        KEEP R4, [R2+8]
        SUM R1, R1, 1
        LET R2, 32
        WEIGH R1, R2
        GOUNDER build
        LET R1, 13
        KEEP R1, [R6+PX]

serve:  FETCH R1, [R6+PX]
        SUM R1, R1, 2
        KEEP R1, [R6+BX]
        LET R1, 17
        KEEP R1, [R6+BY]
        LET R1, 1
        KEEP R1, [R6+DX]
        LET R1, -1
        KEEP R1, [R6+DY]
        VISIT paddle

main:   VISIT steer
        LET R1, TIMER
        FETCH R1, [R1]
        FETCH R2, [R6+LAST]
        TAKE R1, R1, R2
        WEIGH R1, STEP
        GOUNDER main
        LET R1, TIMER
        FETCH R1, [R1]
        KEEP R1, [R6+LAST]
        FETCH R1, [R6+PX]
        KEEP R1, [R6+WAS]
        FETCH R1, [R6+MANUAL]
        WEIGH R1, 0
        GOOTHER byhand
        FETCH R1, [R6+BX]   ; the machine keeps the paddle under the ball
        FETCH R2, [R6+AIM]
        TAKE R1, R1, R2
        WEIGH R1, 0
        GOATLEAST low
        LET R1, 0
low:    WEIGH R1, 26
        GOUNDER high
        LET R1, 26
high:   KEEP R1, [R6+PX]
        GO moved
byhand: LET R1, KEYS
        FETCH R1, [R1]
        FETCH R2, [R6+PX]
        LET R3, 4
        BOTH R3, R1, R3
        GOSAME notleft
        TAKE R2, R2, 2
        GOATLEAST notleft
        LET R2, 0
notleft: LET R3, 8
        BOTH R3, R1, R3
        GOSAME notright
        SUM R2, R2, 2
        WEIGH R2, 26
        GOUNDER notright
        LET R2, 26
notright: KEEP R2, [R6+PX]
moved:  FETCH R1, [R6+PX]
        FETCH R2, [R6+WAS]
        WEIGH R1, R2
        GOSAME still
        VISIT paddle
still:  LET R2, 0           ; rub the ball out
        VISIT ball
        FETCH R1, [R6+BX]
        FETCH R2, [R6+DX]
        SUM R3, R1, R2
        LET R4, 32
        WEIGH R3, R4
        GOUNDER inside
        TAKE R2, R0, R2     ; off a side wall
        KEEP R2, [R6+DX]
        SUM R3, R1, R2
inside: FETCH R1, [R6+BY]
        FETCH R2, [R6+DY]
        SUM R4, R1, R2
        WEIGH R4, 0
        GOATLEAST below
        LET R2, 1           ; off the top
        KEEP R2, [R6+DY]
        SUM R4, R1, R2
below:  WEIGH R4, 3         ; the bricks are on rows 3, 5, 7 and 9
        GOLESS open
        WEIGH R4, 10
        GOATLEAST open
        LET R5, 1
        BOTH R5, R4, R5
        GOSAME open
        TAKE R5, R4, 3
        UP R5, R5, 2        ; (row - 3) / 2 * 8
        DOWN R2, R3, 2
        SUM R5, R5, R2
        LET R2, BRICKS
        SUM R2, R2, R5
        FETCH R1, [R2]
        WEIGH R1, 0
        GOSAME open
        KEEP R0, [R2]
        KEEP R3, [R6+BX]
        COPY R1, R5
        VISIT place
        KEEP R0, [R2]
        KEEP R0, [R2+8]
        FETCH R1, [R6+SCORE]
        SUM R1, R1, 1
        KEEP R1, [R6+SCORE]
        FETCH R2, [R6+DY]
        TAKE R2, R0, R2
        KEEP R2, [R6+DY]
        VISIT shown
        FETCH R1, [R6+LEFT]
        TAKE R1, R1, 1
        KEEP R1, [R6+LEFT]
        GOOTHER main
        GO wall
open:   LET R5, 22          ; the paddle's row
        WEIGH R4, R5
        GOOTHER nopaddle
        FETCH R5, [R6+PX]
        TAKE R5, R3, R5
        WEIGH R5, 6
        GONOTUNDER nopaddle
        LET R2, -1          ; up again, to the side it was hit on
        KEEP R2, [R6+DY]
        WEIGH R5, 3
        GONOTUNDER rightside
        KEEP R2, [R6+DX]
        GO aim
rightside: LET R2, 1
        KEEP R2, [R6+DX]
aim:    FETCH R2, [R6+SEED]
        UP R5, R2, 7
        DIFFER R2, R2, R5
        DOWN R5, R2, 9
        DIFFER R2, R2, R5
        UP R5, R2, 8
        DIFFER R2, R2, R5
        KEEP R2, [R6+SEED]
        LET R5, 3
        BOTH R2, R2, R5
        SUM R2, R2, 1
        KEEP R2, [R6+AIM]
        LET R4, 21
nopaddle: KEEP R3, [R6+BX]
        KEEP R4, [R6+BY]
        LET R5, 23
        WEIGH R4, R5
        GOUNDER draws
        FETCH R1, [R6+MISSES]
        SUM R1, R1, 1
        KEEP R1, [R6+MISSES]
        FETCH R1, [R6+LIVES]
        TAKE R1, R1, 1
        KEEP R1, [R6+LIVES]
        GOSAME newgame
        GO serve
draws:  VISIT shown
        GO main

shown:  KEEP R7, [R6+LINK]
        LET R2, 15
        VISIT ball
        FETCH R7, [R6+LINK]
        BACK

; the ball's cell in the colour R2
ball:   FETCH R1, [R6+BY]
        UP R1, R1, 5
        FETCH R3, [R6+BX]
        SUM R1, R1, R3
        GO draw

; paint the paddle's row from two cells left of it to two right
paddle: KEEP R7, [R6+LINK]
        LET R1, 0
cells:  FETCH R2, [R6+PX]
        TAKE R2, R1, R2
        LET R3, 15
        WEIGH R2, 6
        GOUNDER solid
        LET R3, 0
solid:  COPY R2, R3
        KEEP R1, [R6+WAS]
        LET R3, 704         ; row 22 * 32
        SUM R1, R1, R3
        VISIT draw
        FETCH R1, [R6+WAS]
        SUM R1, R1, 1
        LET R3, 32
        WEIGH R1, R3
        GOUNDER cells
        FETCH R7, [R6+LINK]
        BACK

steer:  LET R1, KEYS
        FETCH R1, [R1]
        LET R2, 12
        BOTH R1, R1, R2
        GOSAME idle
        LET R1, 1
        KEEP R1, [R6+MANUAL]
idle:   BACK

; R2 = the picture word of brick R1
place:  DOWN R2, R1, 3      ; its row
        UP R2, R2, 1
        SUM R2, R2, 3       ; cell row 3, 5, 7 or 9
        UP R2, R2, 4        ; 16 words a cell row
        LET R3, 7
        BOTH R3, R1, R3
        SUM R2, R2, R3
        LET R3, PICTURE
        SUM R2, R2, R3
        BACK

shades: .data 0x3FFF, 0x2AAA, 0x1555, 0x2AAA
" + Cell + @"
vars:   .space 16
";

        public const string Fractal = @"; The Mandelbrot set in fixed point: 8 bits of whole part, 8 of fraction
" + Common + @"CX = 0
CY = 1
WORD = 2
AT = 3
SHIFT = 4
STEP = 12             ; 3/64 of a unit, in 256ths
TURNS = 24

        LET R6, vars
        LET R7, 1024        ; 4.0: further out than this it never comes back
        LET R1, PICTURE
        KEEP R1, [R6+AT]
        LET R1, -282
        KEEP R1, [R6+CY]
row:    LET R1, -563
        KEEP R1, [R6+CX]
word:   LET R1, 0
        KEEP R1, [R6+WORD]
        KEEP R1, [R6+SHIFT]
pixel:  LET R0, 0           ; turns
        LET R1, 0           ; x
        LET R2, 0           ; y
turn:   SCALE R3, R1, R1
        SCALE R4, R2, R2
        SUM R5, R3, R4
        WEIGH R7, R5
        GOUNDER escaped
        SCALE R2, R1, R2    ; y = 2xy + cy
        SUM R2, R2, R2
        FETCH R5, [R6+CY]
        SUM R2, R2, R5
        TAKE R1, R3, R4     ; x = x*x - y*y + cx
        FETCH R5, [R6+CX]
        SUM R1, R1, R5
        SUM R0, R0, 1
        WEIGH R0, TURNS
        GOUNDER turn
        LET R3, 0           ; still here: inside the set, left dark
        GO put
escaped: LET R3, 1          ; the longer it took to get away, the brighter
        WEIGH R0, 3
        GOUNDER put
        LET R3, 2
        WEIGH R0, 5
        GOUNDER put
        LET R3, 3
put:    FETCH R5, [R6+SHIFT]
        UP R3, R3, R5
        FETCH R4, [R6+WORD]
        EITHER R4, R4, R3
        KEEP R4, [R6+WORD]
        SUM R5, R5, 2
        KEEP R5, [R6+SHIFT]
        FETCH R3, [R6+CX]
        SUM R3, R3, STEP
        KEEP R3, [R6+CX]
        WEIGH R5, 16
        GOOTHER pixel
        FETCH R3, [R6+AT]   ; eight pixels make a word
        KEEP R4, [R3]
        SUM R3, R3, 1
        KEEP R3, [R6+AT]
        FETCH R3, [R6+CX]
        LET R4, 205
        WEIGH R3, R4
        GOOTHER word
        FETCH R3, [R6+CY]
        SUM R3, R3, STEP
        KEEP R3, [R6+CY]
        LET R4, 294
        WEIGH R3, R4
        GOOTHER row
        STOP

vars:   .space 8
";

        public const string Sorting = @"; Sixty-four bars, sorted by swapping neighbours
" + Common + @"VALUES = 0x800
COUNT = 64
I = 0
END = 1
A = 2
B = 3
SEED = 4

        LET R6, vars
        LET R1, 0x7A31
        KEEP R1, [R6+SEED]
        LET R1, 0
        KEEP R1, [R6+I]
fill:   FETCH R1, [R6+SEED]
        UP R2, R1, 7
        DIFFER R1, R1, R2
        DOWN R2, R1, 9
        DIFFER R1, R1, R2
        UP R2, R1, 8
        DIFFER R1, R1, R2
        KEEP R1, [R6+SEED]
        LET R2, 63
        BOTH R1, R1, R2
        LET R2, 46
        WEIGH R1, R2
        GONOTUNDER fill
        SUM R3, R1, 2       ; a height from 2 to 47
        FETCH R1, [R6+I]
        LET R2, VALUES
        SUM R2, R2, R1
        KEEP R3, [R2]
        LET R2, 48
        TAKE R2, R2, R3
        LET R4, 2
        VISIT column
        FETCH R1, [R6+I]
        SUM R1, R1, 1
        KEEP R1, [R6+I]
        LET R2, COUNT
        WEIGH R1, R2
        GOUNDER fill

        LET R1, 63
        KEEP R1, [R6+END]
pass:   LET R1, 0
        KEEP R1, [R6+I]
pair:   FETCH R1, [R6+I]
        LET R2, VALUES
        SUM R2, R2, R1
        FETCH R3, [R2]
        FETCH R4, [R2+1]
        WEIGH R4, R3
        GONOTUNDER ordered
        KEEP R4, [R2]
        KEEP R3, [R2+1]
        KEEP R3, [R6+A]
        KEEP R4, [R6+B]
        TAKE R5, R3, R4     ; only the rows that differ change
        LET R2, 48
        TAKE R2, R2, R3
        COPY R3, R5
        LET R4, 0
        VISIT column
        FETCH R1, [R6+I]
        SUM R1, R1, 1
        FETCH R2, [R6+A]
        FETCH R3, [R6+B]
        TAKE R3, R2, R3
        LET R4, 48
        TAKE R2, R4, R2
        LET R4, 2
        VISIT column
ordered: FETCH R1, [R6+I]
        SUM R1, R1, 1
        KEEP R1, [R6+I]
        FETCH R2, [R6+END]
        WEIGH R1, R2
        GOUNDER pair
        VISIT settled       ; the largest has reached its place
        FETCH R1, [R6+END]
        TAKE R1, R1, 1
        KEEP R1, [R6+END]
        GOOTHER pass
        VISIT settled
        STOP

; brighten bar END
settled: KEEP R7, [R6+B]
        FETCH R1, [R6+END]
        LET R2, VALUES
        SUM R2, R2, R1
        FETCH R3, [R2]
        LET R2, 48
        TAKE R2, R2, R3
        LET R4, 3
        VISIT column
        FETCH R7, [R6+B]
        BACK

; column R1, R3 rows from row R2 down, in colour R4
column: UP R5, R2, 3
        DOWN R2, R1, 3
        SUM R5, R5, R2
        LET R2, PICTURE
        SUM R5, R5, R2
        LET R2, 7
        BOTH R2, R1, R2
        UP R2, R2, 1
        UP R4, R4, R2
        LET R0, 3
        UP R0, R0, R2
dot:    FETCH R2, [R5]
        EITHER R2, R2, R0
        DIFFER R2, R2, R0
        EITHER R2, R2, R4
        KEEP R2, [R5]
        SUM R5, R5, 8
        TAKE R3, R3, 1
        GOOTHER dot
        BACK

vars:   .space 8
";

        public const string Hello = @"; Text with a font of 3x5 dots, one word a letter
" + Common + @"AT = 0                ; the letter being written
X = 1
Y = 2
SIZE = 3
INK = 4
GLYPH = 5
GX = 6
GY = 7
PX = 8
PY = 9
SX = 10
SY = 11
LINE = 12

        LET R6, vars
        LET R1, lines
        KEEP R1, [R6+LINE]
line:   FETCH R1, [R6+LINE]
        FETCH R2, [R1]
        WEIGH R2, 0
        GOSAME done
        KEEP R2, [R6+AT]
        FETCH R2, [R1+1]
        KEEP R2, [R6+X]
        FETCH R2, [R1+2]
        KEEP R2, [R6+Y]
        FETCH R2, [R1+3]
        KEEP R2, [R6+SIZE]
        FETCH R2, [R1+4]
        KEEP R2, [R6+INK]
        SUM R1, R1, 5
        KEEP R1, [R6+LINE]
letter: FETCH R1, [R6+AT]
        FETCH R2, [R1]
        WEIGH R2, 0
        GOSAME line
        LET R3, 'A'
        TAKE R2, R2, R3
        LET R3, font
        SUM R3, R3, R2
        FETCH R2, [R3]
        UP R2, R2, 1        ; the first dot in the sign bit
        KEEP R2, [R6+GLYPH]
        LET R2, 0
        KEEP R2, [R6+GX]
        KEEP R2, [R6+GY]
        FETCH R2, [R6+X]
        KEEP R2, [R6+PX]
        FETCH R2, [R6+Y]
        KEEP R2, [R6+PY]
dot:    FETCH R1, [R6+GLYPH]
        WEIGH R1, 0
        GOATLEAST blank
        VISIT block
blank:  FETCH R1, [R6+GLYPH]
        UP R1, R1, 1
        KEEP R1, [R6+GLYPH]
        FETCH R1, [R6+PX]
        FETCH R2, [R6+SIZE]
        SUM R1, R1, R2
        KEEP R1, [R6+PX]
        FETCH R1, [R6+GX]
        SUM R1, R1, 1
        KEEP R1, [R6+GX]
        WEIGH R1, 3
        GOUNDER dot
        LET R1, 0
        KEEP R1, [R6+GX]
        FETCH R1, [R6+X]
        KEEP R1, [R6+PX]
        FETCH R1, [R6+PY]
        SUM R1, R1, R2
        KEEP R1, [R6+PY]
        FETCH R1, [R6+GY]
        SUM R1, R1, 1
        KEEP R1, [R6+GY]
        WEIGH R1, 5
        GOUNDER dot
        FETCH R1, [R6+X]    ; three dots and a gap further on
        UP R2, R2, 2
        SUM R1, R1, R2
        KEEP R1, [R6+X]
        FETCH R1, [R6+AT]
        SUM R1, R1, 1
        KEEP R1, [R6+AT]
        GO letter
done:   STOP

; a square of SIZE pixels at PX, PY
block:  KEEP R7, [R6+SY+2]
        LET R1, 0
        KEEP R1, [R6+SY]
across: LET R1, 0
        KEEP R1, [R6+SX]
along:  FETCH R1, [R6+PX]
        FETCH R2, [R6+SX]
        SUM R1, R1, R2
        FETCH R2, [R6+PY]
        FETCH R3, [R6+SY]
        SUM R2, R2, R3
        FETCH R4, [R6+INK]
        VISIT plot
        FETCH R1, [R6+SX]
        SUM R1, R1, 1
        KEEP R1, [R6+SX]
        FETCH R2, [R6+SIZE]
        WEIGH R1, R2
        GOUNDER along
        FETCH R1, [R6+SY]
        SUM R1, R1, 1
        KEEP R1, [R6+SY]
        WEIGH R1, R2
        GOUNDER across
        FETCH R7, [R6+SY+2]
        BACK

; pixel R1, R2 in colour R4
plot:   UP R3, R2, 3
        DOWN R5, R1, 3
        SUM R3, R3, R5
        LET R5, PICTURE
        SUM R3, R3, R5
        LET R5, 7
        BOTH R5, R1, R5
        UP R5, R5, 1
        LET R0, 3
        UP R0, R0, R5
        UP R5, R4, R5
        FETCH R2, [R3]
        EITHER R2, R2, R0
        DIFFER R2, R2, R0
        EITHER R2, R2, R5
        KEEP R2, [R3]
        BACK

; text, left, top, size, colour
lines:  .data hello, 4, 4, 3, 3
        .data from, 17, 24, 2, 1
        .data nand, 17, 36, 2, 2
        .data 0
hello:  .data ""HELLO"", 0
from:   .data ""FROM"", 0
nand:   .data ""NAND"", 0
font:   .data 0b010_101_111_101_101, 0b110_101_110_101_110, 0b011_100_100_100_011, 0b110_101_101_101_110  ; ABCD
        .data 0b111_100_110_100_111, 0b111_100_110_100_100, 0b011_100_101_101_011, 0b101_101_111_101_101  ; EFGH
        .data 0b111_010_010_010_111, 0b001_001_001_101_010, 0b101_101_110_101_101, 0b100_100_100_100_111  ; IJKL
        .data 0b101_111_111_101_101, 0b110_101_101_101_101, 0b010_101_101_101_010, 0b110_101_110_100_100  ; MNOP
        .data 0b010_101_101_111_011, 0b110_101_110_101_101, 0b011_100_010_001_110, 0b111_010_010_010_010  ; QRST
        .data 0b101_101_101_101_111, 0b101_101_101_101_010, 0b101_101_111_111_101, 0b101_101_010_101_101  ; UVWX
        .data 0b101_101_010_010_010, 0b111_001_010_100_111                                              ; YZ
vars:   .space 16
";

        public static readonly Program[] All =
        {
            new Program("Serpent", "Arrows or WASD steer. Left alone, the program plays it.", Serpent),
            new Program("Rally", "Left and right (arrows or A, D) move the paddle. Left alone, the program plays it.", Rally),
            new Program("Fractal", "The Mandelbrot set, with the hardware's fixed-point multiply.", Fractal),
            new Program("Sorting", "Bubble sort of 64 bars.", Sorting),
            new Program("Hello", "Text from a font of 3×5 dots kept as data.", Hello),
        };
    }
}
