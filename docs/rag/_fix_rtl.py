import zipfile, shutil, re, os, sys

src = sys.argv[1] if len(sys.argv) > 1 else 'LightRAG.docx'
root, ext = os.path.splitext(src)
bak = root + '.backup' + ext
if not os.path.exists(bak):
    shutil.copyfile(src, bak)

zin = zipfile.ZipFile(src, 'r')
items = {name: zin.read(name) for name in zin.namelist()}
infos = zin.infolist()
zin.close()

doc = items['word/document.xml'].decode('utf-8')
before = doc.count('<w:rtl/>')

# All <w:rPr> blocks in this document are run-level (verified).
def add_rtl(m):
    block = m.group(0)
    if '<w:rtl/>' in block or '<w:rtl ' in block:
        return block
    return block[:-len('</w:rPr>')] + '<w:rtl/></w:rPr>'

doc = re.sub(r'<w:rPr>.*?</w:rPr>', add_rtl, doc, flags=re.DOTALL)
after = doc.count('<w:rtl/>')
items['word/document.xml'] = doc.encode('utf-8')

zout = zipfile.ZipFile(src, 'w', zipfile.ZIP_DEFLATED)
for info in infos:
    zout.writestr(info, items[info.filename])
zout.close()

print('rtl before:', before, 'after:', after)
