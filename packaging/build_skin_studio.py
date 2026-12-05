"""Build MSI and one-click EXE with 64-bit CPython 3.8–3.12 on Windows.

Usage: py -3.11 packaging/build_skin_studio.py original-v2.8.0.exe Codex-Skin-Studio-2.8.5.msi
"""
import hashlib
import re
import os
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

import msilib as msi
from msilib import schema, sequence
from theme_confirmation import update_confirmation

ORIGINAL = '280ac72df7f3ca8fcd0fc79c28f4d2a8052e57eadb897131551ca50d0256bfd5'
VERSION = '2.8.5'
PRODUCT = '{B101A50F-C0E0-4F55-99C2-113CF5A75EF2}'
COMPONENT = '{4DF61F37-5FE5-40CF-A749-E6056EA1376A}'
HERE = Path(__file__).resolve().parent
FRAMEWORK = Path(os.environ['WINDIR']) / 'Microsoft.NET/Framework64/v4.0.30319'
RESOURCES = ('Animated', 'Still', 'Daisy', 'DaisyStill', 'Glance', 'SettingsCss',
             'SettingsJs', 'ControlsJs', 'Notices')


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
    script = script.replace("if (activateTheme && skin === 'native') { skin = lastTheme; save(); }", '')
    return update_confirmation(script)


def compile_exe(stage, output, *args):
    subprocess.run([str(FRAMEWORK / 'csc.exe'), '/nologo', '/target:winexe', '/platform:x64',
                    '/optimize+', '/codepage:65001', '/out:' + str(output), *map(str, args)],
                   cwd=stage, check=True)


def build_launcher(original, stage):
    if hashlib.sha256(original.read_bytes()).hexdigest() != ORIGINAL:
        raise ValueError('Expected the published v2.8.0 executable')
    extractor = stage / 'ExtractResources.exe'
    subprocess.run([str(FRAMEWORK / 'csc.exe'), '/nologo', '/target:exe', '/out:' + str(extractor),
                    str(HERE / 'ExtractResources.cs')], check=True)
    subprocess.run([str(extractor), str(original), *RESOURCES], cwd=stage, check=True)
    for name, transform in [('SettingsCss', colors), ('SettingsJs', preferences)]:
        path = stage / name
        source = path.read_bytes()
        result = transform(source.decode('utf-8')).encode('utf-8')
        # Preserve the original resource padding where possible; longer text is also valid.
        path.write_bytes(result.ljust(len(source), b' '))
    binary = stage / 'CodexSkinStudio.exe'
    compile_exe(stage, binary, '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll',
                '/r:System.Net.Http.dll', '/r:System.Web.Extensions.dll', '/r:Microsoft.CSharp.dll',
                *['/resource:' + name + ',' + name for name in RESOURCES], HERE / 'StudioLauncher.cs')
    return binary


def build_msi(binary, destination, stage):
    db = msi.init_database(str(destination), schema, 'Codex Skin Studio', PRODUCT, VERSION, 'Revy')
    msi.add_tables(db, sequence)
    summary = db.GetSummaryInformation(4)
    summary.SetProperty(msi.PID_WORDCOUNT, 10)  # Compressed payload, per-user privileges.
    summary.Persist()
    def rows(table, values):
        msi.add_data(db, table, values)
    rows('Property', [('ARPURLINFOABOUT', 'https://github.com/revylc/codex-skin-studio'),
                      ('UpgradeCode', '{8FDFA59D-18B2-4826-A477-51B39BA37978}')])
    upgrade = '{8FDFA59D-18B2-4826-A477-51B39BA37978}'
    rows('Upgrade', [(upgrade, None, VERSION, None, 0, None, 'PREVIOUSSTUDIO')])
    rows('Property', [('SecureCustomProperties', 'PREVIOUSSTUDIO')])
    db.OpenView("UPDATE `InstallExecuteSequence` SET `Sequence`=1501 WHERE `Action`='RemoveExistingProducts'").Execute(None)
    helper = stage / 'StartupPreference.exe'
    compile_exe(stage, helper, HERE / 'StartupPreference.cs')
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
    rows('Registry',[('UserMarker',1,r'Software\Revy\CodexSkinStudio','PackageVersion',VERSION,'Launcher')])
    cab = msi.CAB('payload.cab')
    index, identifier = cab.append(str(binary), binary.name, 'LauncherExe')
    rows('File', [(identifier,'Launcher','STUDIO.EXE|' + binary.name,binary.stat().st_size,VERSION+'.0',None,512,index)])
    for ident, directory in [('Login','StartupFolder'),('Menu','ProgramMenuFolder')]:
        rows('Shortcut', [(ident,directory,'STUDIO|Codex Skin Studio','Launcher','[#LauncherExe]','--apply',
                           'Launch Codex with the saved theme',None,None,None,1,'APPDIR')])
    cab.commit(db)
    db.Commit()


def build(original, destination, stage):
    binary = build_launcher(original, stage)
    package = stage / 'SkinStudio.msi'
    build_msi(binary, package, stage)
    digest = hashlib.sha256(binary.read_bytes()).hexdigest()
    package_info = stage / 'PackageInfo.cs'
    package_info.write_text(
        f'[assembly: System.Reflection.AssemblyVersion("{VERSION}.0")]\n'
        f'[assembly: System.Reflection.AssemblyFileVersion("{VERSION}.0")]\n'
        f'internal static class PackageInfo {{\n'
        f'    internal const string Product = "{PRODUCT}";\n'
        f'    internal const string LauncherDigest = "{digest}";\n'
        '}\n', encoding='utf-8')
    setup = stage / 'Setup.exe'
    compile_exe(stage, setup, *['/r:' + str(FRAMEWORK / 'WPF' / lib) for lib in
                                ('UIAutomationClient.dll', 'UIAutomationTypes.dll', 'WindowsBase.dll')],
                '/resource:SkinStudio.msi,Package', package_info, HERE / 'ApplySkin.cs')
    shutil.copyfile(package, destination)
    shutil.copyfile(setup, destination.with_suffix('.exe'))
    print('Built both installers. Launcher SHA-256:', digest)


if __name__ == '__main__':
    if len(sys.argv) != 3 or Path(sys.argv[2]).suffix.lower() != '.msi':
        sys.exit(__doc__)
    with tempfile.TemporaryDirectory() as folder:
        build(Path(sys.argv[1]).resolve(), Path(sys.argv[2]).resolve(), Path(folder))
