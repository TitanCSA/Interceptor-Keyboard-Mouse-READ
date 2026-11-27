# Interceptor Keyboard Mouse READ

SDK C++17 et filtres clavier/souris pour Windows x64. La variante READ capture les événements au retour de la lecture des pilotes de classe Windows. Les interfaces du SDK de la famille sont conservées.

## Télécharger

| Édition | Version | Contenu |
|---|---|---|
| Démo | 1.0.6.0 | Installateur graphique, console, exemples et essai d’une heure par démarrage |
| Release à clé dédiée | [1.0.4.0](https://github.com/TitanCSA/Interceptor-Keyboard-Mouse-READ/releases/tag/release-1.0.4.0) | Pilote signé par Microsoft, installateurs, SDK et outil d’activation. Activation en attente du service de licences. |
| Release historique | 1.0.3.0 | Installateurs, exemples et outil d’activation par clé |

Les packages Windows intègrent les pilotes et catalogues signés par Microsoft.

- [Versions et téléchargements](https://github.com/TitanCSA/Interceptor-Keyboard-Mouse-READ/releases)
- [Présentation et SDK](https://licences.configcsa.com/interceptor-keyboard-mouse-read)
- [Achat et activation](https://licences.configcsa.com/interceptor-keyboard-mouse-read/achat)

## Installer

Ouvrez `InterceptorSetup.exe` ou `InterceptorSetupConsole.exe`. L’installation configure le pilote et son filtre READ. Redémarrez si l’installateur le demande. Dans l’édition Release, ouvrez ensuite `InterceptorActivation.exe` et activez la clé de la famille correspondante.

## SDK et exemples

Le SDK se trouve dans [Interceptor](Interceptor). Les sources des [exemples console](Examples/Console) et [graphiques](Examples/UI) sont incluses. Le ZIP de chaque édition contient les exécutables d’exemple.

```powershell
cmake -S . -B build -G "Visual Studio 17 2022" -A x64
cmake --build build --config Release
```

Les exemples console sont générés dans `bin/Native`. Pour compiler l’exemple graphique, lancez `Examples/UI/Build.ps1` avec `-BridgePath bin/Native/InterceptorViewerBridge.dll`.

## Sources des installateurs

- [Interface graphique](InstallerUI)
- [Interface console](InstallerConsole)
- [Sources Release](InstallerRelease)

Pour reconstruire les installateurs de la démo, extrayez l’archive de compilation de la version correspondante, puis utilisez ses dossiers `Payload` et `Recovery`.

```powershell
.\Build-ReadInstallers.ps1 -SignedPayload C:\BuildInputs\Payload -RecoveryDirectory C:\BuildInputs\Recovery
```

Le code source du pilote noyau reste privé.
