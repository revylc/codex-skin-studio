"""Build on Windows with CPython 3.8–3.12. Pass the original v2.8.0 EXE and output MSI paths."""
import hashlib
import re
import os
import subprocess
import struct
import sys
import tempfile
from pathlib import Path

import msilib as msi
from msilib import schema, sequence

ORIGINAL = '280ac72df7f3ca8fcd0fc79c28f4d2a8052e57eadb897131551ca50d0256bfd5'
PRODUCT = '{F25BE0B4-92B8-40F3-8B35-839E125C3283}'
COMPONENT = '{85AAEE73-2D07-4504-8037-3F5E3D75B280}'


def update_resource(image, prefix, transform):
    start = image.index(prefix)
    size, = struct.unpack_from('<I', image, start - 4)
    source = bytes(image[start:start + size]).decode('utf-8')
    result = transform(source).encode('utf-8')
    if len(result) > size:
        raise ValueError('Updated resource exceeds its allocated size')
    image[start:start + size] = result.ljust(size, b' ')


def colors(css):
    # Pair foreground and surface tokens from the running Codex version.
    for color in ('#241c21', '#172025'):
        css = css.replace('--reze-base: ' + color, '--reze-base: var(--color-surface,Canvas)')
    for color in ('#332830', '#263236'):
        css = css.replace('--reze-input: ' + color, '--reze-input: var(--color-surface-secondary,Canvas)')
    css = css.replace('color:#f2efeb!important', 'color:var(--color-text,CanvasText)!important')
    # Anchor the fade to the image so resizing the panel cannot reveal its edge.
    surface = ':is(.main-surface,[data-app-shell-main-surface=default])'
    start = css.index(':root[data-reze-skin] ' + surface)
    end = css.index(':root[data-reze-skin="daisy"] ' + surface, start)
    cafe = ':root[data-reze-skin="cafe"] '
    artwork = surface + '::before'
    css = css[:start] + f"""
{cafe}{surface} {{background:var(--reze-base)!important;isolation:isolate}}
{cafe}{artwork} {{
  content:"";position:absolute;inset:0 0 0 auto;height:100%;width:auto;
  aspect-ratio:432/768;max-width:100%;pointer-events:none;z-index:-1;
  background:var(--reze-picture) right center/auto 100% no-repeat;
  mask-image:linear-gradient(90deg,transparent,#0002 22%,#0008 54%,black 94%);
  opacity:.38;
}}
{cafe}body:has([data-user-message-bubble],[data-local-conversation-final-assistant]) {artwork} {{opacity:.25}}
""" + css[end:]
    css = css.replace('opacity:.82', 'opacity:.34').replace('opacity:.53', 'opacity:.16')
    css += '''
:root[data-reze-skin] :is(.main-surface,.app-shell-left-panel,[data-app-shell-main-surface=default]) {color:var(--color-text,CanvasText)}
:root[data-reze-skin] .composer-surface-chrome ::placeholder {color:var(--color-text-secondary,GrayText)}
'''
    css = re.sub(r' *\r?\n *', '\n', css)
    return re.sub(r'([;:{,]) +', r'\1', css)


def preferences(script):
    # An explicit selection of the native theme must survive login as well.
    return script.replace("if (activateTheme && skin === 'native') { skin = lastTheme; save(); }", '')


def build(original, destination, stage):
    image = bytearray(original.read_bytes())
    if hashlib.sha256(image).hexdigest() != ORIGINAL:
        raise ValueError('Expected the published v2.8.0 executable')
    update_resource(image, b':root[data-reze-skin=', colors)
    update_resource(image, b'(function installSkinOptions', preferences)
    digest = hashlib.sha256(image).hexdigest()
    binary = stage / ('CodexSkinStudio-v2.8.0-' + digest[:12] + '.exe')
    binary.write_bytes(image)
    db = msi.init_database(str(destination), schema, 'Codex Skin Studio', PRODUCT, '2.8.3', 'Revy')
    msi.add_tables(db, sequence)
    summary = db.GetSummaryInformation(4)
    summary.SetProperty(msi.PID_WORDCOUNT, 10)  # Compressed payload, per-user privileges.
    summary.Persist()
    def rows(table, values):
        msi.add_data(db, table, values)
    rows('Property', [('ARPURLINFOABOUT', 'https://github.com/revylc/codex-skin-studio'),
                      ('UpgradeCode', '{8FDFA59D-18B2-4826-A477-51B39BA37978}')])
    upgrade = '{8FDFA59D-18B2-4826-A477-51B39BA37978}'
    rows('Upgrade', [(upgrade, None, '2.8.3', None, 0, None, 'PREVIOUSSTUDIO')])
    rows('Property', [('SecureCustomProperties', 'PREVIOUSSTUDIO')])
    db.OpenView("UPDATE `InstallExecuteSequence` SET `Sequence`=1501 WHERE `Action`='RemoveExistingProducts'").Execute(None)
    helper = stage / 'StartupPreference.exe'
    compiler = Path(os.environ['WINDIR']) / 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
    subprocess.run([str(compiler), '/nologo', '/target:winexe', '/platform:x64', '/out:' + str(helper),
                    str(Path(__file__).with_name('StartupPreference.cs'))], check=True)
    rows('Binary', [('StartupPreference', msi.Binary(str(helper)))])
    for action, operation, rollback, order, condition in [
            ('UndoEnableStudio', 'uninstall', True, 5890, 'NOT Installed'),
            ('EnableStudio', 'install', False, 5891, 'NOT Installed'),
            ('UndoRestoreNative', 'install', True, 2580, 'REMOVE="ALL"'),
            ('RestoreNative', 'uninstall', False, 2581, 'REMOVE="ALL"')]:
        rows('CustomAction', [(action, 1026 + (256 if rollback else 0), 'StartupPreference', operation)])
        rows('InstallExecuteSequence', [(action, condition, order)])
    rows('Directory', [('TARGETDIR', None, 'SourceDir'), ('LocalAppDataFolder','TARGETDIR','.'),
                       ('APPDIR','LocalAppDataFolder','SKINST~1|CodexSkinStudio'),
                       ('DesktopFolder','TARGETDIR','.'), ('StartupFolder','TARGETDIR','.'),
                       ('ProgramMenuFolder','TARGETDIR','.')])
    rows('Feature', [('Studio',None,'Codex Skin Studio',None,1,1,'APPDIR',0)])
    rows('Component', [('Launcher',COMPONENT,'APPDIR',4,None,'UserMarker')])
    rows('FeatureComponents', [('Studio','Launcher')])
    rows('Registry',[('UserMarker',1,r'Software\Revy\CodexSkinStudio','PackageVersion','2.8.3','Launcher')])
    cab = msi.CAB('payload.cab')
    index, identifier = cab.append(str(binary), binary.name, 'LauncherExe')
    rows('File', [(identifier,'Launcher','STUDIO.EXE|' + binary.name,len(image),'2.8.0.0',None,512,index)])
    for ident, directory in [('Login','StartupFolder'),('Menu','ProgramMenuFolder')]:
        rows('Shortcut', [(ident,directory,'STUDIO|Codex Skin Studio','Launcher','[#LauncherExe]',None,
                           'Launch Codex with the saved theme',None,None,None,1,'APPDIR')])
    cab.commit(db)
    db.Commit()


if __name__ == '__main__':
    with tempfile.TemporaryDirectory() as folder:
        build(Path(sys.argv[1]), Path(sys.argv[2]), Path(folder))
