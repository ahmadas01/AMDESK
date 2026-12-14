# AMDESK

AMDESK is a remote desktop application for individuals and teams. Use it to help a friend, family member or colleague with the device owner’s permission. The same application can give and receive support.

## Downloads

Download verified public packages from [the AMDESK website](https://amdesk.amnet.web.id/). Only packages displayed as available on that page are ready for distribution. Build candidates in Actions are not public release installers.

Windows 64-bit distribution **1.5.5.2** includes the blue AMDESK identity and preset AMDESK connection and account API services. Run the downloaded `AMDESK.exe`; it installs for the current Windows user and creates Desktop/Start Menu shortcuts. Keep using those shortcuts for launcher-managed updates. This portable distribution does not promise control of the Windows secure desktop or UAC prompts.

Android and Linux packages have separate build, signing and startup checks. See the website for their current availability and platform limitations.

## Connect

Open AMDESK on both devices. Enter the other device’s ID and have its owner approve the session. No management account is needed for basic remote access. Verify the other person’s identity and end access when assistance is complete.

## Optional account and contacts

Activated AMDESK accounts require a password and authenticator code. Accounts are currently invited through the console. The API server is preset to `https://amdesk.amnet.web.id`.

Personal contacts synchronize between the application and console. Organization inventory address books can also be read in the application, within the operator’s assigned scope; edit those inventory entries in the web console. Inventory visibility is not a server-enforced remote-session access policy.

## Windows updates

The Windows workflow checks the newest stable upstream release daily. It builds AMDESK with its own branding and service defaults and publishes after the build and updater tests pass. A changed upstream source or failed build leaves the previous published AMDESK release available.

The launcher checks this repository for updates when opened, at most once daily. It restricts downloads to the repository, verifies the published SHA256 digest and package identity, and extracts into a separate version directory. A downloaded update becomes current on the next launch; an existing remote session is not forcibly stopped. Failed or offline checks leave the installed version usable. Windows packages are currently unsigned; system protections are not disabled.

Android uses a separate AMDESK signing identity. The private signing key is not stored in this repository. Automatic signed Android publishing and a Linux automatic updater are not enabled yet.

## Source and license

AMDESK is based on RustDesk. Original copyright notices and the AGPL-3.0 license are retained. This fork is not an official upstream release and does not include a license to proprietary upstream server components.

Corresponding modified source archives accompany releases. Windows source includes the generated bridge sources, `hbb_common`, branding patch and launcher. Android/Linux build recipes include their platform branding and packaging changes. The fork’s upstream tree is a reference snapshot; the AMDESK workflows check out the selected stable source and apply the recorded branding steps.

The AMDESK management console and account/contact API are separately implemented. A passing startup smoke test does not substitute for a consent-based remote session test on two physical devices.

## Support

Email: darknet677@gmail.com

Website: https://amdesk.amnet.web.id/
