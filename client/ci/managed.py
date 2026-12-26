"""For gdb, from stacks.sh: the C# methods whose addresses lie on the stack of the main thread. gdb cannot walk through code that Mono
made while running, but Mono knows its own addresses: mono_pmip."""
import gdb

gdb.execute("set unwindonsignal on")
gdb.execute("set scheduler-locking on")
gdb.execute("thread 1", to_string=True)
pid = gdb.selected_inferior().pid
code, top = [], 0
sp = int(gdb.parse_and_eval("(unsigned long)$sp"))
for line in open(f"/proc/{pid}/maps"):
    field = line.split()
    low, high = (int(x, 16) for x in field[0].split("-"))
    # Code that is in no file is Mono's.
    if "x" in field[1] and (len(field) < 6 or field[5].startswith("[anon")): code.append((low, high))
    if low <= sp < high: top = high
words = min(top - sp, 512 * 1024) // 8
stack = gdb.selected_inferior().read_memory(sp, words * 8).cast("B").cast("Q")
shown, before = 0, ""
for address in [int(gdb.parse_and_eval("(unsigned long)$pc")), *stack]:
    if not any(low <= address < high for low, high in code): continue
    try: name = gdb.parse_and_eval(f"((char *(*)(void *)) mono_pmip)((void *) {address})")
    except gdb.error as e: print("managed:", e); break
    if not int(name): continue
    text = name.string(errors="replace").split("[{")[0].split(" + 0x")[0].strip()
    if text != before: print(" ", text); shown += 1
    before = text
    if shown >= 150: break
print(f"managed: {shown} methods, {len(code)} pieces of code")
