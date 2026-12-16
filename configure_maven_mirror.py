from pathlib import Path
import shutil
import os
root=Path(shutil.which("flutter")).resolve().parents[1]
files=list((root/"packages/flutter_tools/gradle").rglob("*.gradle*"))+list(Path("flutter/android").rglob("*.gradle*"))
changed=0
for file in files:
    if not file.is_file(): continue
    text=file.read_text(encoding="utf-8")
    if "mavenCentral()" in text:
        file.write_text(text.replace("mavenCentral()", 'maven { url = uri("https://maven-central.storage-download.googleapis.com/maven2/") }'),encoding="utf-8")
        changed+=1
assert changed>0,"Expected Flutter Maven repository configuration missing"
print("Configured HTTPS Maven Central mirror in",changed,"Gradle files")
# Pub-cache plugins have independent buildscript repositories (for example
# desktop_drop's Android Gradle plugin). A CI-only init script also covers those
# repositories without changing dependency versions or TLS validation.
gradle_home = Path(os.environ.get('GRADLE_USER_HOME', Path.home()/'.gradle'))
init = gradle_home/'init.d/amdesk-maven-central.gradle'
init.parent.mkdir(parents=True, exist_ok=True)
init.write_text('''
def amdeskCentralMirror = { repository ->
    if (repository instanceof org.gradle.api.artifacts.repositories.MavenArtifactRepository) {
        def host = repository.url.host
        if (host == 'repo.maven.apache.org' || host == 'repo1.maven.org') {
            repository.url = uri('https://maven-central.storage-download.googleapis.com/maven2/')
        }
    }
}
gradle.beforeProject { project ->
    project.repositories.all(amdeskCentralMirror)
    project.buildscript.repositories.all(amdeskCentralMirror)
}
''', encoding='utf-8')
print('Configured CI Maven mirror for plugin buildscript repositories')
