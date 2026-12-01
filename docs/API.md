# Interceptor Keyboard Mouse READ

Pilote clavier et souris pour Windows 10 et 11 x64. Le filtre intercepte les entrées au retour de la lecture dans les pilotes de classe Windows. Le pilote gère la file. Le SDK C++17 fournit les opérations de lecture et d’envoi.

## Télécharger et installer

- [Démo 1.0.11.26](https://github.com/TitanCSA/Interceptor-Keyboard-Mouse-READ/releases/tag/demo-1.0.11.26), essai d’une heure par démarrage.
- [Édition commerciale et activation](https://licences.configcsa.com/interceptor-keyboard-mouse-read/achat).
- [Guide d’installation et SDK](https://licences.configcsa.com/interceptor-keyboard-mouse-read/docs).

Extrayez le ZIP et lancez `Installers/InterceptorSetup.exe` ou `Installers/InterceptorSetupConsole.exe`. Redémarrez si demandé. Si un pilote Interceptor incompatible est déjà installé, désinstallez-le avec son propre installateur, puis redémarrez avant d’installer READ. Pour la désinstallation, utilisez l’interface graphique ou `InterceptorSetupConsole.exe /uninstall`. Après un redémarrage demandé par la désinstallation, relancez-la pour terminer le nettoyage.

L’édition commerciale requiert l’activation avec `InterceptorActivation.exe`. Les ZIP de la démo et de l’édition commerciale contiennent les pilotes et catalogues signés par Microsoft.

## SDK natif

Incluez `SDK/Interceptor/NativeReadOutput.h`. Le SDK public de ce dépôt cible la démo. L’édition commerciale fournit son SDK dans le ZIP entreprise.

| Fonction | Comportement |
|---|---|
| `InterceptorRead::Receive(timeout)` | Renvoie un lot d’entrées de la file noyau. Le délai est en millisecondes. Une file vide à l’expiration donne un tableau vide. |
| `InterceptorRead::Send(input)` | Envoie une entrée vers son `DeviceID`. Pour rediriger l’entrée, affectez un identifiant compatible issu de `ListDevices()`. |
| `InterceptorRead::ListDevices()` | Renvoie les identifiants disponibles. Chaque identifiant contient le type clavier ou souris. Actualisez la liste après un rebranchement. |

Une entrée reçue puis ignorée n’est pas renvoyée. En cas de saturation de la file, les nouvelles entrées excédentaires passent normalement à Windows et `Receive` signale le débordement.

L’[exemple C++](ReadExample.cpp) énumère les périphériques et renvoie le premier lot reçu. Pour le compiler, lancez `cmake -S . -B build -A x64` puis `cmake --build build --config Release`.

Les [sources des installateurs](../Installer) sont regroupées dans `Installer/UI` et `Installer/Console`.
Pour compiler les deux, extrayez le dossier `Payload` du [ZIP de compilation de la démo](https://github.com/TitanCSA/Interceptor-Keyboard-Mouse-READ/releases/download/demo-1.0.11.26/Interceptor-Keyboard-Mouse-READ-Demo-1.0.11.26-BuildInputs.zip), puis lancez cette commande depuis la racine du dépôt.

```powershell
.\Installer\Build.ps1 -Payload C:\BuildInputs\Payload -OutputDirectory C:\BuildInputs\Installers
```

Les sources des anciennes versions sont accessibles dans leurs tags Git.
