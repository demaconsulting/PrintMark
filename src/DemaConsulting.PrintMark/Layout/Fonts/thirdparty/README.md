# Third-Party Font Data

This folder holds font data that PrintMark bundles unmodified. The folder is named `thirdparty` so that the spelling and
Markdown checks of the repository skip the vendored files.

## Liberation Fonts 2.1.5

- **Folder**: `liberation-fonts-2.1.5/`
- **Files**: twelve TrueType faces (Liberation Sans, Liberation Serif, and Liberation Mono, each in Regular, Bold,
  Italic, and Bold Italic), `LICENSE`, and `AUTHORS`
- **Source**: `https://github.com/liberationfonts/liberation-fonts/files/7261482/liberation-fonts-ttf-2.1.5.tar.gz`
  (release 2.1.5 of the binary TrueType archive, 2,385,008 bytes)
- **Archive SHA-256**: `7191C669BF38899F73A2094ED00F7B800553364F90E2637010A69C0E268F25D0`
- **Modification**: none; the files are byte-identical to the archive content
- **License**: SIL Open Font License, Version 1.1 (see `liberation-fonts-2.1.5/LICENSE`). Digitized data copyright
  (c) 2010 Google Corporation with Reserved Font Arimo, Tinos and Cousine; copyright (c) 2012 Red Hat, Inc. with
  Reserved Font Name Liberation.

The license allows bundling, embedding, and redistributing the fonts with software, provided that the copyright notice
and license text travel with them and that the fonts are not sold by themselves. PrintMark satisfies this by packing
`LICENSE`, `AUTHORS`, and this file in the NuGet package under `licenses/thirdparty/`. The Reserved Font Name
"Liberation" is not used for anything that PrintMark modifies, because PrintMark modifies nothing. Writing a subset of a
face into a PDF file is embedding, which the license and the embedding permission bits (`fsType`) of the fonts allow.

### SHA-256 of the files

```text
bd62a0672d0b9b6710b01df434c80ad54fa5f0835207eb7b17b7a761463067bb  LiberationMono-Bold.ttf
79451f3c09fe25116098853b7a2ca6e2436220ccc11af022979adbcf195be130  LiberationMono-BoldItalic.ttf
605c01c711b44480a7508d349dfbf3264e81fa43d69e61cfa7d10b86e764c4d1  LiberationMono-Italic.ttf
f2b83c763e8afd21709333370bed4774337fae82267937e2b5aea7e2fbd922c1  LiberationMono-Regular.ttf
788abee4c806d660e8aee46689dd8540cd4bb98da03dcc9d171ce3efd99a9173  LiberationSans-Bold.ttf
698da70fc191cc5f33ad4d6d3fe830fe4624b898ea2e3169955928b7c491f1ee  LiberationSans-BoldItalic.ttf
e5bae5c4cde31f22142753855f4f8fb86da6ff39955ed3c0a11248b0d16948b0  LiberationSans-Italic.ttf
76d04c18ea243f426b7de1f3ad208e927008f961dc5945e5aad352d0dfde8ee8  LiberationSans-Regular.ttf
d754ba427cfe0bca54ae052384baa8f842da5bd6550ad4da024ac441e7a7d5ce  LiberationSerif-Bold.ttf
f17db8af71e24d2066b587546021d4f0b296be389512b658dec3c09affeb11a7  LiberationSerif-BoldItalic.ttf
0e3dea9f8d613e006ccfa62201f33e265d19167bd0907725c3e145368b04fc2e  LiberationSerif-Italic.ttf
058ea80864aef09a23f45cbec2bb5400bc3dfbdea01c3f10538a21fcb497fb74  LiberationSerif-Regular.ttf
```

### Updating

Download the new archive, verify its SHA-256 against the release, replace the files in a new versioned folder, update
this file, the project file entries that embed and pack the files, and the OTS design for Liberation Fonts, then re-run
the OTS tests.
