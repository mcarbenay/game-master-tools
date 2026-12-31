# Essai audio

Petit programme jetable qui valide le moteur audio
[SoundFlow](https://github.com/LSXPrime/SoundFlow) sur le Raspberry Pi avant de
construire le serveur. En 23 secondes, il enchaîne :

1. une musique en boucle avec un fondu d'entrée ;
2. un fondu enchaîné vers une deuxième musique ;
3. deux effets superposés (tonnerre et cloche) ;
4. un fondu de sortie, puis la charge du processeur et la mémoire utilisée.

Sans fichier, il joue des sons de synthèse.

## Lancer sur le Pi (système 64 bits)

```sh
tar xzf essai-audio-pi64.tar.gz
./essai-audio/essai-audio --liste              # sorties audio disponibles
./essai-audio/essai-audio                      # sortie par défaut
./essai-audio/essai-audio --sortie 1 taverne.mp3 combat.flac
```

Formats acceptés par cet essai : WAV, MP3 et FLAC.

## Compiler

```sh
dotnet run -c Release                          # sur la machine de développement
dotnet publish -c Release -r linux-arm64 --self-contained \
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -o publication/essai-audio
```
