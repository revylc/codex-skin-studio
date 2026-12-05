"""Test the installed launcher's named resources exported by ExtractResources.cs."""
import argparse
import base64
from pathlib import Path

from playwright.sync_api import sync_playwright


def check(resources, previous):
    settings = (resources / 'SettingsJs').read_text(encoding='utf-8-sig').strip()
    controls = (resources / 'ControlsJs').read_text(encoding='utf-8-sig')
    variables = []
    for resource, variable in [('Animated', 'cafe-motion'), ('Still', 'cafe-still'),
                               ('DaisyStill', 'daisy-still')]:
        data = base64.b64encode((resources / resource).read_bytes()).decode('ascii')
        variables.append(f'--{variable}:url("data:image/webp;base64,{data}")')
    css = ':root{' + ';'.join(variables) + '}' + (resources / 'SettingsCss').read_text(encoding='utf-8-sig')
    fixture = '<main class="main-surface" style="width:800px;height:540px;position:relative"></main>'
    # Use the app identity only inside this isolated fixture, like the original UI tests.
    install = """([css,skin,mode]) => {
        const location = {protocol:'app:', hostname:'-'};
        localStorage.setItem('reze.skin-options.v2', JSON.stringify({skin,mode}));
        return """ + settings + """(css, 'zh-CN', true);
    }"""
    with sync_playwright() as pw:
        browser = pw.chromium.launch()
        page = browser.new_page()
        page.route('https://fixture.invalid/', lambda route: route.fulfill(body=fixture, content_type='text/html'))
        for skin, mode, missing in [('cafe', 'still', False), ('cafe', 'animate', False),
                                    ('daisy', 'still', False), ('native', 'still', False),
                                    ('cafe', 'still', True)]:
            page.goto('https://fixture.invalid/')
            page.add_script_tag(content=controls)
            if missing:
                page.add_style_tag(content='.main-surface::before {background-image:none!important}')
            confirmed = page.evaluate(install, [css, skin, mode])
            has_art = page.locator('main').evaluate(
                "el => getComputedStyle(el, '::before').backgroundImage.includes('blob:')")
            assert has_art == (skin == 'cafe' and not missing), (skin, mode, has_art)
            assert confirmed == (not missing and not (previous and skin == 'cafe')), (skin, mode, confirmed)
            print(f'{skin} {mode}: hasArtwork={has_art}, confirmed={confirmed}')
        browser.close()


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('resources', type=Path)
    parser.add_argument('--previous', action='store_true', help='reproduce the 2.8.4 cafe failure')
    args = parser.parse_args()
    check(args.resources, args.previous)
