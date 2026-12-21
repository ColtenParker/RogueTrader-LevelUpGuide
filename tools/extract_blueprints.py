import tarfile,pickle,sys,json
src,out=sys.argv[1:3]
keep={}
with tarfile.open(src,'r|') as t:
    for m in t:
        n=m.name
        if m.isfile() and n.endswith('.jbp') and '/Blueprints/' in n and n.startswith('WhRtModificationTemplate/Blueprints/'):
            p=n.split('Blueprints/',1)[1]
            if p.startswith(('World/Dialogs','World/Areas','Loot','FX','World/Cutscenes')): continue
            b=t.extractfile(m).read()
            keep[p]=b
pickle.dump(keep,open(out,'wb'))
print(len(keep))
