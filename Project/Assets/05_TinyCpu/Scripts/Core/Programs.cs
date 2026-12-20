// Miguel Rodríguez Gallego
namespace LogicSim.TinyCpu
{
    /// <summary> Programs written for this computer. Each ends in "@END, 0;JMP", a loop of two that the runner takes as the end </summary>
    public static class Programs
    {
        public static readonly (string name, string description, string source)[] All =
        {
            ("Sum", "Adds 1 to 20 into R0 (210)", @"// R0 = 1 + 2 + ... + 20
    @i
    M=1
    @sum
    M=0
(LOOP)
    @i
    D=M
    @20
    D=D-A
    @STORE
    D;JGT       // i > 20: done
    @i
    D=M
    @sum
    M=D+M
    @i
    M=M+1
    @LOOP
    0;JMP
(STORE)
    @sum
    D=M
    @R0
    M=D
(END)
    @END
    0;JMP"),

            ("Multiply", "R2 = R0 × R1 by repeated addition (13 × 17 = 221)", @"// R2 = R0 * R1
    @13
    D=A
    @R0
    M=D
    @17
    D=A
    @R1
    M=D
    @R2
    M=0
(LOOP)
    @R1
    D=M
    @END
    D;JEQ       // nothing left to add
    @R0
    D=M
    @R2
    M=D+M
    @R1
    M=M-1
    @LOOP
    0;JMP
(END)
    @END
    0;JMP"),

            ("Fibonacci", "The first 13 Fibonacci numbers into RAM[32..44], up to 233", @"// RAM[32..44] = 1, 1, 2, 3, 5, ... 233
    @1
    D=A
    @32
    M=D
    @33
    M=D
    @34
    D=A
    @p
    M=D
(LOOP)
    @p
    D=M
    @45
    D=D-A
    @END
    D;JGE       // past RAM[44]
    @p
    A=M
    A=A-1
    D=M         // RAM[p-1]
    A=A-1
    D=D+M       // + RAM[p-2]
    @p
    A=M
    M=D
    @p
    M=M+1
    @LOOP
    0;JMP
(END)
    @END
    0;JMP"),

            ("Bubble sort", "Sorts eight bytes in RAM[32..39], swapping neighbours until a pass needs no swap", @"// Eight values below 128, so signed comparisons work
    @90
    D=A
    @32
    M=D
    @13
    D=A
    @33
    M=D
    @77
    D=A
    @34
    M=D
    @5
    D=A
    @35
    M=D
    @120
    D=A
    @36
    M=D
    @42
    D=A
    @37
    M=D
    @99
    D=A
    @38
    M=D
    @1
    D=A
    @39
    M=D
(PASS)
    @swapped
    M=0
    @32
    D=A
    @p
    M=D
(COMPARE)
    @p
    D=M
    @39
    D=D-A
    @CHECK
    D;JGE       // p reached the last value: the pass is over
    @p
    A=M
    D=M         // RAM[p]
    A=A+1
    D=D-M       // - RAM[p+1]
    @NEXT
    D;JLE       // already in order
    @p
    A=M
    D=M
    @tmp
    M=D         // tmp = RAM[p]
    @p
    A=M
    A=A+1
    D=M
    @p
    A=M
    M=D         // RAM[p] = RAM[p+1]
    @tmp
    D=M
    @p
    A=M
    A=A+1
    M=D         // RAM[p+1] = tmp
    @swapped
    M=1
(NEXT)
    @p
    M=M+1
    @COMPARE
    0;JMP
(CHECK)
    @swapped
    D=M
    @PASS
    D;JNE
(END)
    @END
    0;JMP"),
        };
    }
}
