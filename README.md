# Interceptor Keyboard Mouse READ

SDK et pilotes pour claviers et souris compatibles sur Windows x64. Le filtre READ traite les lectures clavier et souris au niveau des pilotes de classe Windows. Le SDK est compatible C++17.

## Télécharger et comprendre les éditions

| Édition | Version | Accès |
|---|---|---|
| Démo | 1.0.8.0 | [ZIP public et exemples](https://github.com/TitanCSA/Interceptor-Keyboard-Mouse-READ/releases/download/demo-1.0.8.0/Interceptor-Keyboard-Mouse-READ-Demo-1.0.8.0.zip) · une heure d’essai par démarrage |
| Release | 1.0.7.0 | [Achat et téléchargement privé](https://licences.configcsa.com/interceptor-keyboard-mouse-read/achat) · clé dédiée à cette édition |

Les pilotes et catalogues de ces versions sont signés par Microsoft. [Présentation](https://licences.configcsa.com/interceptor-keyboard-mouse-read) · [Installation et guide C++](https://licences.configcsa.com/interceptor-keyboard-mouse-read/docs) · [Référence SDK](docs/API.md)

## Installer et faire un premier essai

1. Extrait le ZIP sur Windows 10 ou 11 x64. Si une autre édition Interceptor est installée, désinstalle-la avec son installeur, puis redémarre Windows.
2. Lance `InterceptorSetup.exe` en administrateur, ou exécute `InterceptorSetupConsole.exe /install` dans un terminal administrateur. Dans le ZIP Release, les deux fichiers se trouvent dans `Installers/`.
3. Redémarre si l’installateur le demande. Pour la Release, ouvre ensuite `InterceptorActivation.exe` et entre la clé de cette édition.
4. Lance un seul [exemple](Examples/Console) à la fois. Pour tester le clavier, l’exemple 01 échange H et J. Pour la souris, l’exemple 03 inverse le mouvement vertical.

Pour désinstaller, utilise l’interface de l’installateur ou `InterceptorSetupConsole.exe /uninstall`, puis termine le redémarrage demandé. Le [guide de dépannage](https://licences.configcsa.com/interceptor-keyboard-mouse-read/docs#errors) couvre les erreurs d’installation et de capture.

## Utiliser ou compiler le SDK

Intègre les deux fichiers [Interceptor.h et Interceptor.cpp](Interceptor) au même projet C++17. Pour la Release, utilise les fichiers du ZIP obtenu après achat. Les [exemples console](Examples/Console) et [graphiques](Examples/UI) sont disponibles ici.

```powershell
cmake -S . -B build -G "Visual Studio 17 2022" -A x64
cmake --build build --config Release
```

Les exécutables console sont générés dans `bin/Native`. Pour construire l’exemple graphique, utilise `Examples/UI/Build.ps1` avec `-BridgePath bin/Native/InterceptorViewerBridge.dll`.

## Sources des installateurs

[Interface graphique](InstallerUI) · [Interface console](InstallerConsole) · [Sources de l’installateur Release](InstallerRelease)

Pour compiler les installateurs Démo, extrais le [ZIP BuildInputs](https://github.com/TitanCSA/Interceptor-Keyboard-Mouse-READ/releases/download/demo-1.0.8.0/Interceptor-Keyboard-Mouse-READ-Demo-1.0.8.0-BuildInputs.zip) du téléchargement de la même version, puis passe ses dossiers `Payload` et `Recovery` au script.

```powershell
.\Build-ReadInstallers.ps1 -SignedPayload C:\BuildInputs\Payload -RecoveryDirectory C:\BuildInputs\Recovery
```

Le code source du pilote noyau reste privé.
