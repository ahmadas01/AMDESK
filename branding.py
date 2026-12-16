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
    config::HARD_SETTINGS.write().unwrap().insert("disable-installation".to_owned(), "Y".to_owned());
    config::BUILTIN_SETTINGS.write().unwrap().insert("hide-powered-by-me".to_owned(), "Y".to_owned());''')
# AMDESK only checks its own release manifest; upstream installers remain disabled.
replace('src/common.rs', 'pub async fn do_check_software_update() -> hbb_common::ResultType<()> {', 'pub async fn do_check_software_update() -> hbb_common::ResultType<()> {\n    if get_app_name() == "AMDESK" {\n        let platform = if cfg!(target_os = "android") {\n            if cfg!(target_arch = "aarch64") { "android-arm64" }\n            else if cfg!(target_arch = "arm") { "android-armv7" }\n            else { "android-x86_64" }\n        } else if cfg!(target_os = "windows") {\n            if cfg!(target_pointer_width = "32") { "windows-x86" } else { "windows-x64" }\n        } else if cfg!(target_os = "linux") { "linux-x64" } else { return Ok(()); };\n        let client = create_http_client_async(TlsType::Rustls, false);\n        let response = client.get("https://amdesk.amnet.web.id/static/amdesk-updates/stable.json")\n            .timeout(std::time::Duration::from_secs(10)).send().await?;\n        if response.url().scheme() != "https" || response.url().host_str() != Some("amdesk.amnet.web.id") || !response.status().is_success() {\n            bail!("AMDESK update service unavailable");\n        }\n        if response.content_length().unwrap_or(0) > 32768 { bail!("AMDESK update response too large"); }\n        let bytes = response.bytes().await?;\n        if bytes.len() > 32768 { bail!("AMDESK update response too large"); }\n        let manifest: serde_json::Value = serde_json::from_slice(&bytes)?;\n        let release = &manifest["platforms"][platform];\n        let version = release["version"].as_str().unwrap_or("");\n        let parts = version.split(\'.\').map(str::parse::<u32>).collect::<Result<Vec<_>,_>>()?;\n        if parts.len() != 3 { bail!("Invalid AMDESK update version"); }\n        let current = crate::VERSION.split(\'.\').map(str::parse::<u32>).collect::<Result<Vec<_>,_>>()?;\n        let revision = release["revision"].as_u64().unwrap_or(0);\n        let url = release["url"].as_str().unwrap_or("");\n        if !url.starts_with("https://amdesk.amnet.web.id/en/") || url.len() > 256 { bail!("Invalid AMDESK download location"); }\n        let newer = parts > current || (parts == current && revision > 7);\n        let update_url = if newer { url.to_owned() } else { String::new() };\n        #[cfg(feature = "flutter")]\n        {\n            let event = serde_json::json!({"name":"check_software_update_finish", "url":update_url});\n            if let Ok(data) = serde_json::to_string(&event) {\n                let _ = crate::flutter::push_global_event(crate::flutter::APP_TYPE_MAIN, data);\n            }\n        }\n        *SOFTWARE_UPDATE_URL.lock().unwrap() = update_url;\n        return Ok(());\n    }')
# Prominent AMDESK identity inside the application, independent of the OS title icon.
replace('flutter/lib/common.dart', 'Widget loadLogo() => const _Logo();', """Widget loadLogo() => Padding(
  padding: const EdgeInsets.symmetric(horizontal: 14, vertical: 18),
  child: Row(
    mainAxisSize: MainAxisSize.min,
    children: [
      loadIcon(34),
      const SizedBox(width: 10),
      const Text('AMDESK', style: TextStyle(fontSize: 22, fontWeight: FontWeight.w800, letterSpacing: 0.6)),
    ],
  ),
);""")
replace('src/ui/index.tis', '<div .left-pane style={incoming_only ? "width:*" : ""}>\n                    <div>', '<div .left-pane style={incoming_only ? "width:*" : ""}>\n                    <div>\n                        <div .amdesk-brand style="flow:horizontal; height:34px; margin:12px 0 18px;"><img src={handler.get_icon()} style="size:34px;"/><span style="font-size:22px; font-weight:bold; line-height:34px; margin-left:10px;">AMDESK</span></div>')
replace('src/common.rs', 'pub fn check_software_update() {\n    if is_custom_client() {', 'pub fn check_software_update() {\n    if is_custom_client() && get_app_name() != "AMDESK" {')
# Product-facing names and URLs; copyright and license notices are preserved.
for name in ['flutter/lib/desktop/pages/desktop_setting_page.dart', 'flutter/lib/mobile/pages/settings_page.dart']:
    p = Path(name)
    text = p.read_text(encoding='utf-8')
    assert "translate('About RustDesk')" in text, 'About UI changed'
    text = text.replace("translate('About RustDesk')", "'About AMDESK'")
    text = text.replace('https://rustdesk.com/privacy.html', 'https://amdesk.amnet.web.id/en/#privacy')
    text = text.replace('https://rustdesk.com/', 'https://amdesk.amnet.web.id/')
    text = text.replace("launchUrlString('https://rustdesk.com')", "launchUrlString('https://amdesk.amnet.web.id/')")
    text = text.replace("Text('rustdesk.com',", "Text('amdesk.amnet.web.id',")
    text = text.replace("Text(translate('Keep RustDesk background service'))", "Text('Keep AMDESK background service')")
    p.write_text(text, encoding='utf-8')
replace('flutter/lib/desktop/pages/desktop_home_page.dart', '  Widget buildHelpCards(String updateUrl) {', """  Widget buildHelpCards(String updateUrl) {
    if (bind.mainGetAppNameSync() == 'AMDESK' &&
        updateUrl.startsWith('https://amdesk.amnet.web.id/en/') && !isCardClosed) {
      return buildInstallCard('AMDESK', 'A new AMDESK version is available.', 'Update',
        () async { await launchUrl(Uri.parse(updateUrl)); }, closeButton: true);
    }""")
replace('flutter/lib/mobile/pages/connection_page.dart', "final url = 'https://rustdesk.com/download';", "final url = updateUrl;")
replace('flutter/lib/common.dart', 'void checkUpdate() {', """Timer? _amdeskUpdateTimer;
void checkUpdate() {
  if (!isWeb && bind.mainGetAppNameSync() == 'AMDESK') {
    if (_amdeskUpdateTimer != null) return;
    platformFFI.registerEventHandler(kCheckSoftwareUpdateFinish, kCheckSoftwareUpdateFinish,
      (Map<String, dynamic> evt) async {
        if (evt['url'] is String) stateGlobal.updateUrl.value = evt['url'];
      });
    _amdeskUpdateTimer = Timer.periodic(const Duration(hours: 6), (_) { bind.mainGetSoftwareUpdateUrl(); });
    Timer(const Duration(seconds: 3), () { bind.mainGetSoftwareUpdateUrl(); });
    return;
  }""")
# Sciter 32-bit uses its existing update banner and AMDESK web downloads.
p = Path('src/ui/index.tis')
text = p.read_text(encoding='utf-8').replace('https://rustdesk.com/privacy.html', 'https://amdesk.amnet.web.id/en/#privacy')
text = text.replace('software_update_url && !disable_installation && !show_install_daemon', 'software_update_url && (!disable_installation || handler.get_app_name() == \"AMDESK\") && !show_install_daemon')
text = text.replace('There is a newer version of {handler.get_app_name()} ({handler.get_new_version()}) available.', 'A new version of {handler.get_app_name()} is available.')
text = text.replace("url='https://rustdesk.com'", "url='https://amdesk.amnet.web.id/'")
p.write_text(text,encoding='utf-8')
replace('flutter/windows/runner/main.cpp', 'std::wstring app_name = L"RustDesk";', 'std::wstring app_name = L"AMDESK";')
replace('flutter/lib/desktop/widgets/tabbar_widget.dart', '"RustDesk",', '"AMDESK",')
for old, new in [('"RustDesk Remote Desktop"', '"AMDESK Remote Desktop"'), ('"InternalName", "rustdesk"', '"InternalName", "AMDESK"'), ('"OriginalFilename", "rustdesk.exe"', '"OriginalFilename", "AMDESK.exe"'), ('"ProductName", "RustDesk"', '"ProductName", "AMDESK"')]:
    replace('flutter/windows/runner/Runner.rc', old, new)

svg = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 256 256"><rect width="256" height="256" rx="54" fill="#3058ed"/><path d="M31 183 96 74q12-20 25 0l54 91h-35l-32-55-44 73z" fill="#fff"/><path d="M139 84h39q49 0 49 49t-49 50h-64l-20-31h36l8 12h39q25 0 25-31t-25-30h-27z" fill="#fff"/></svg>'
Path('flutter/assets/icon.svg').write_text(svg)
Path('res/icon.svg').write_text(svg)
Path('AMDESK-BUILD.json').write_text(json.dumps({'name': 'AMDESK', 'server': SERVER, 'key': KEY, 'branding_revision': 3, 'product_revision': 7, 'api_server': 'https://amdesk.amnet.web.id', 'icon_sha256': 'efcff7466e8ad5f58acf44f6deead40823d815ff7696d432e3068ba43d698f9c', 'upstream_commit': subprocess.check_output(['git', 'rev-parse', 'HEAD'], text=True).strip()}, indent=2))
print('AMDESK branding and VPS defaults applied; upstream automatic installer disabled.')
