# gdb script: each call of the functions in $SPY (symbols, space separated): its first argument, what it returns and,
# for "symbol+out", the int its 2nd argument points to. Only changes are printed.
import gdb, os
gdb.execute('set pagination off'); gdb.execute('set debuginfod enabled off'); gdb.execute('set breakpoint pending on')
gdb.execute('handle SIGPWR SIGXCPU nostop noprint pass')
last = {}
class Fin(gdb.FinishBreakpoint):
    def __init__(s, name, this, out):
        super().__init__(gdb.newest_frame(), internal=True); s.n, s.t, s.o = name, this, out
    def stop(s):
        r = int(gdb.parse_and_eval('$rax')) & 0xffffffff
        o = int(gdb.parse_and_eval('*(int*)%d' % s.o)) if s.o else None
        k = (s.n, s.t)
        if last.get(k) != (r, o):
            last[k] = (r, o); print('RET %s this=%x returns %d (bool %d) out=%s' % (s.n, s.t, r, r & 255, o), flush=True)
        return False
class B(gdb.Breakpoint):
    def __init__(s, sym, out): super().__init__(sym, internal=False); s.sym, s.out = sym, out
    def stop(s):
        a = int(gdb.parse_and_eval('$rdi')); b = int(gdb.parse_and_eval('$rsi')) if s.out else 0
        Fin(s.sym[4:44], a, b); return False
for w in os.environ["SPY"].split():
    out = w.endswith('+out'); B(w[:-4] if out else w, out)
gdb.execute('run'); gdb.execute('kill')
