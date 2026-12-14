from pathlib import Path
import hashlib
import json
import re
import subprocess

SERVER = '43.129.43.226'
KEY = 'yRydmq3bBjIqN4NkFZfrn0LesTj7y+nXiIq713hG7E8='


def replace(path, old, new):
    path = Path(path)
    text = path.read_text(encoding='utf-8')
    if text.count(old) != 1:
        raise RuntimeError(f'Upstream changed: expected one match in {path}: {old[:80]}')
    path.write_text(text.replace(old, new), encoding='utf-8')


replace('libs/hbb_common/src/config.rs', 'RwLock::new("RustDesk".to_owned())', 'RwLock::new("AMDESK".to_owned())')
replace('libs/hbb_common/src/config.rs', 'RwLock::new("".to_owned());\n    pub static ref EXE_RENDEZVOUS_SERVER', f'RwLock::new("{SERVER}:21116".to_owned());\n    pub static ref EXE_RENDEZVOUS_SERVER')
replace('libs/hbb_common/src/config.rs', 'pub const RENDEZVOUS_SERVERS: &[&str] = &["rs-ny.rustdesk.com"];', f'pub const RENDEZVOUS_SERVERS: &[&str] = &["{SERVER}"];')
replace('libs/hbb_common/src/config.rs', 'pub const RS_PUB_KEY: &str = "OeVuKk5nlHiXp+APNn0Y3pC1Iwpwn44JGqrQCsWqmBw=";', f'pub const RS_PUB_KEY: &str = "{KEY}";')
replace('src/common.rs', 'pub fn load_custom_client() {', '''pub fn load_custom_client() {
    {
        let mut defaults = config::DEFAULT_SETTINGS.write().unwrap();
        defaults.insert("custom-rendezvous-server".to_owned(), "43.129.43.226:21116".to_owned());
        defaults.insert("relay-server".to_owned(), "43.129.43.226:21117".to_owned());
        defaults.insert("api-server".to_owned(), "https://amdesk.amnet.web.id".to_owned());
        defaults.insert("key".to_owned(), "yRydmq3bBjIqN4NkFZfrn0LesTj7y+nXiIq713hG7E8=".to_owned());
    }
    config::HARD_SETTINGS.write().unwrap().insert("disable-installation".to_owned(), "Y".to_owned());''')
# The AMDESK launcher owns updates. Never offer an upstream RustDesk replacement.
replace('src/common.rs', 'pub async fn do_check_software_update() -> hbb_common::ResultType<()> {', 'pub async fn do_check_software_update() -> hbb_common::ResultType<()> {\n    if get_app_name() == "AMDESK" {\n        return Ok(());\n    }')
replace('flutter/windows/runner/main.cpp', 'std::wstring app_name = L"RustDesk";', 'std::wstring app_name = L"AMDESK";')
replace('flutter/lib/desktop/widgets/tabbar_widget.dart', '"RustDesk",', '"AMDESK",')
for old, new in [('"RustDesk Remote Desktop"', '"AMDESK Remote Desktop"'), ('"InternalName", "rustdesk"', '"InternalName", "AMDESK"'), ('"OriginalFilename", "rustdesk.exe"', '"OriginalFilename", "AMDESK.exe"'), ('"ProductName", "RustDesk"', '"ProductName", "AMDESK"')]:
    replace('flutter/windows/runner/Runner.rc', old, new)

svg = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256"><rect width="256" height="256" rx="54" fill="#3058ed"/><path d="M31 183 96 74q12-20 25 0l54 91h-35l-32-55-44 73z" fill="#fff"/><path d="M139 84h39q49 0 49 49t-49 50h-64l-20-31h36l8 12h39q25 0 25-31t-25-30h-27z" fill="#fff"/></svg>'
Path('flutter/assets/icon.svg').write_text(svg)
Path('res/icon.svg').write_text(svg)
Path('AMDESK-BUILD.json').write_text(json.dumps({'name': 'AMDESK', 'server': SERVER, 'key': KEY, 'branding_revision': 2, 'api_server': 'https://amdesk.amnet.web.id', 'icon_sha256': 'efcff7466e8ad5f58acf44f6deead40823d815ff7696d432e3068ba43d698f9c', 'upstream_commit': subprocess.check_output(['git', 'rev-parse', 'HEAD'], text=True).strip()}, indent=2))
print('AMDESK branding and VPS defaults applied; upstream automatic installer disabled.')
