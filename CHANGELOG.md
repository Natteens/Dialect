# [1.0.0](https://github.com/Natteens/Dialect/compare/v0.6.1...v1.0.0) (2026-12-23)


* feat!: rebuild Dialect authoring, runtime and debugging for 1.0 ([a6b53d0](https://github.com/Natteens/Dialect/commit/a6b53d0fb190c32cdf15e0b5bad434d5b59dddb4))


### BREAKING CHANGES

* Unity 6000.7 and Localization 2.0.0 are now the minimum versions.
The Variable mode was removed from DialectText, along with DialectText.Blackboard, VariableReference and Resolve(context). Connect the variable to the text port instead.
The type option was removed from the Select node: the type is chosen on its port, and existing Select nodes fall back to String until it is set again.
Custom flow nodes implement PausesFlow instead of WaitsForInput, and ReadText now takes the port label.
DialectProjectSettings.VisualizationEnabled and VisualizationChanged are now RuntimeDebugEnabled and RuntimeDebugChanged.
DialectAuthoredTextResolver and the unused NodeUtility helpers were removed.

## [0.6.1](https://github.com/Natteens/Dialect/compare/v0.6.0...v0.6.1) (2026-11-06)


### Bug Fixes

* **editor:** compile Text (DialectText) graph variables ([f6007a2](https://github.com/Natteens/Dialect/commit/f6007a240408010e4b211b1cf4e3af538bf328db))

# [0.6.0](https://github.com/Natteens/Dialect/compare/v0.5.0...v0.6.0) (2026-09-07)


### Features

* expand Dialect built-in graph nodes ([0096650](https://github.com/Natteens/Dialect/commit/0096650dcb6a8a8a0f0931abb29032c67352c0fa))

# [0.5.0](https://github.com/Natteens/Dialect/compare/v0.4.0...v0.5.0) (2026-09-07)


### Features

* overhaul Dialect authoring experience ([ac6b90c](https://github.com/Natteens/Dialect/commit/ac6b90cc1ec0d5b3c1dbe5d7ccd026a4c7a44b75))

# [0.4.0](https://github.com/Natteens/Dialect/compare/v0.3.1...v0.4.0) (2026-09-06)


### Features

* complete Dialect authoring and debugging toolkit ([d64ffc0](https://github.com/Natteens/Dialect/commit/d64ffc01f30256b642ee8612d05f81c0e4b643c3))

## [0.3.1](https://github.com/Natteens/Dialect/compare/v0.3.0...v0.3.1) (2026-09-06)


### Bug Fixes

* create and import dialogue graphs reliably ([993a990](https://github.com/Natteens/Dialect/commit/993a990282a136af824e99ce6849a2291f4b5f3b))

# [0.3.0](https://github.com/Natteens/Dialect/compare/v0.2.2...v0.3.0) (2026-09-06)


### Features

* modernize Dialect for Unity 6.6 ([dd22c72](https://github.com/Natteens/Dialect/commit/dd22c7295442c1c6109bc048e486eb62fd62f14d))

## [0.2.2](https://github.com/Natteens/Dialect/compare/v0.2.1...v0.2.2) (2026-09-02)


### Bug Fixes

* support Graph Toolkit across Unity 6 ([a804bf9](https://github.com/Natteens/Dialect/commit/a804bf9d67e93995ef0e790770db961bd12deac1))

## [0.2.1](https://github.com/Natteens/dialect/compare/v0.2.0...v0.2.1) (2026-08-04)


### Bug Fixes

* **package:** remove obsolete Graph Toolkit dependency ([2463344](https://github.com/Natteens/dialect/commit/2463344bf6032cf029e9da03a6b9c5b06107d03b))

# [0.2.0](https://github.com/Natteens/dialect/compare/v0.1.2...v0.2.0) (2026-06-17)


### Features

* Use PascalCase accessors for ports and variables ([924613e](https://github.com/Natteens/dialect/commit/924613e4716f542c79e15ccf544176ec249b44fb))

## [0.1.2](https://github.com/Natteens/dialect/compare/v0.1.1...v0.1.2) (2025-12-23)


### Bug Fixes

* Remove Unity/UPM dependency filtering from release workflow ([ad2f002](https://github.com/Natteens/dialect/commit/ad2f002d6a132c100d8a84f2e2810bfc2d7f3af0))

## [0.1.1](https://github.com/Natteens/dialect/compare/v0.1.0...v0.1.1) (2025-12-23)


### Bug Fixes

* Refactor runtime node system and node conversion ([1a51748](https://github.com/Natteens/dialect/commit/1a51748b37193027c7bfaa1b183f006fbd6aff9c))

# 📝 Changelog

Todas as mudanças notáveis neste projeto serão documentadas neste arquivo.

O formato é baseado em [Keep a Changelog](https://keepachangelog.com/pt-BR/1.0.0/),
e este projeto adere ao [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Não Lançado]

## [0.1.0] - 2025-10-21

### Adicionado
- ✨ Estrutura inicial do pacote Unity
- 📦 Configuração do Package Manager
- 📚 Documentação básica
- 🧪 Estrutura de testes
- 📋 Exemplos e amostras

### Mudado
- Nada ainda

### Removido
- Nada ainda

### Corrigido
- Nada ainda

---

Os tipos de mudanças são:
- **Adicionado** para novas funcionalidades
- **Mudado** para mudanças em funcionalidades existentes
- **Depreciado** para funcionalidades que serão removidas em breve
- **Removido** para funcionalidades removidas
- **Corrigido** para correções de bugs
- **Segurança** para vulnerabilidades
