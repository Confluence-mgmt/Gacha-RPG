# What stood on a page before and is missing now, for a change of the kit that must take nothing away (T-282). Two folders that `preview.mjs shots` has written, of main and of the branch:
#   python3 -I lost.py <before> <after> [<ending>=<reason> ...]      a piece whose id has this ending may be gone, and why
# It cannot run in the check: that builds one version only. Exit 1: something is gone and nobody said why.
import json,os,sys
before,after,*may=sys.argv[1:];may=dict(m.split('=',1) for m in may);bad=0;said={};pages=0
def ids(folder,page):
    out=set()
    for glass in sorted(os.listdir(f'{folder}/{page}')):
        f=f'{folder}/{page}/{glass}/layout.json'
        if os.path.exists(f): out|={(glass,e['id']) for e in json.load(open(f))['elements']}
    return out
for page in sorted(os.listdir(before)):
    if not os.path.isdir(f'{before}/{page}'): continue
    if not os.path.isdir(f'{after}/{page}'): print('no such page any more:',page);bad=1;continue
    pages+=1
    for glass,i in sorted(ids(before,page)-ids(after,page)):
        why=next((w for end,w in may.items() if i.endswith(end)),None)
        if why: said[why]=said.get(why,0)+1
        else: print(page,glass,i);bad=1
print(pages,'pages,',*(f'{n} times: {w};' for w,n in said.items()) if said else ('nothing is gone',));sys.exit(bad)
