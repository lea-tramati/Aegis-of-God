# Police japonaise — Kage No Hana

## Installation de NotoSerifJP (5 minutes)

### Étape 1 — Téléchargement
1. Ouvre [fonts.google.com](https://fonts.google.com)
2. Recherche **"Noto Serif JP"**
3. Clique **Download family**
4. Extrais l'archive → copie **`NotoSerifJP-Regular.ttf`** ici (`Assets/Fonts/`)

### Étape 2 — Créer le TMP Font Asset
1. Dans Unity : **Window > TextMeshPro > Font Asset Creator**
2. Paramètres :

| Champ | Valeur |
|---|---|
| Source Font File | NotoSerifJP-Regular |
| Sampling Point Size | 36 |
| Padding | 5 |
| Atlas Resolution | **2048 × 2048** |
| Character Set | **Custom Characters** |

3. Dans **Custom Characters**, colle exactement ces caractères :
```
神盾影道光闇魂剣風炎月星水天地武力霧間美のを曲者
```

4. Clique **Generate Font Atlas**
5. Quand c'est généré → **Save** → sauvegarde sous `Assets/Fonts/NotoSerifJP SDF.asset`

### Étape 3 — Appliquer
Relance **Tools > Apply Aegis Aesthetic — Japanese Dark Fantasy**

La police sera trouvée automatiquement et assignée à `KanjiDecoration` et `KanjiRain`.

---

## Pourquoi NotoSerifJP ?

- Libre de droits (licence OFL)
- Tracés fins inspirés des caractères gravés sur bois (woodblock print)
- Parfaitement lisible à grande taille ET à petite taille
- Cohérent avec la typographie de l'aperçu HTML (`Noto Serif JP` via Google Fonts)

## Alternative : YuMincho / Yu Mincho

Sur Windows, la police **Yu Mincho** est préinstallée et supporte les kanji.
Si tu veux l'utiliser : cherche `yumin.ttf` dans `C:\Windows\Fonts\`
et répète les étapes 2-3 avec ce fichier.
