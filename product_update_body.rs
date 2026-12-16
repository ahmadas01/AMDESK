        let platform = if cfg!(target_os = "android") {
            if cfg!(target_arch = "aarch64") { "android-arm64" }
            else if cfg!(target_arch = "arm") { "android-armv7" }
            else { "android-x86_64" }
        } else if cfg!(target_os = "windows") {
            if cfg!(target_pointer_width = "32") { "windows-x86" } else { "windows-x64" }
        } else if cfg!(target_os = "linux") { "linux-x64" } else { return Ok(()); };
        let client = create_http_client_async(TlsType::Rustls, false);
        let response = client.get("https://amdesk.amnet.web.id/static/amdesk-updates/stable.json")
            .timeout(std::time::Duration::from_secs(10)).send().await?;
        if response.url().scheme() != "https" || response.url().host_str() != Some("amdesk.amnet.web.id") || !response.status().is_success() {
            bail!("AMDESK update service unavailable");
        }
        if response.content_length().unwrap_or(0) > 32768 { bail!("AMDESK update response too large"); }
        let bytes = response.bytes().await?;
        if bytes.len() > 32768 { bail!("AMDESK update response too large"); }
        let manifest: serde_json::Value = serde_json::from_slice(&bytes)?;
        let release = &manifest["platforms"][platform];
        let version = release["version"].as_str().unwrap_or("");
        let parts = version.split('.').map(str::parse::<u32>).collect::<Result<Vec<_>,_>>()?;
        if parts.len() != 3 { bail!("Invalid AMDESK update version"); }
        let current = crate::VERSION.split('.').map(str::parse::<u32>).collect::<Result<Vec<_>,_>>()?;
        let revision = release["revision"].as_u64().unwrap_or(0);
        let url = release["url"].as_str().unwrap_or("");
        if !url.starts_with("https://amdesk.amnet.web.id/en/") || url.len() > 256 { bail!("Invalid AMDESK download location"); }
        let newer = parts > current || (parts == current && revision > 7);
        let update_url = if newer { url.to_owned() } else { String::new() };
        #[cfg(feature = "flutter")]
        {
            let event = serde_json::json!({"name":"check_software_update_finish", "url":update_url});
            if let Ok(data) = serde_json::to_string(&event) {
                let _ = crate::flutter::push_global_event(crate::flutter::APP_TYPE_MAIN, data);
            }
        }
        *SOFTWARE_UPDATE_URL.lock().unwrap() = update_url;
        return Ok(());
