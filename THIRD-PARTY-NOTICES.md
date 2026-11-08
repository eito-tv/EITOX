# Avisos de terceros

## ONNX Runtime (incluido en EITOX)
- Paquete: `Microsoft.ML.OnnxRuntime` 1.31.1 — https://github.com/microsoft/onnxruntime
- Licencia: MIT. Copyright (c) Microsoft Corporation.
- Uso: ejecutar en el propio PC el modelo de «Eliminar fondo» del Creador de Sprays.

## anime-segmentation (descargado al primer uso, no incluido)
- Modelo: `isnetis.onnx` de SkyTNT — https://huggingface.co/skytnt/anime-seg (revisión `493cb60893f47441b26ec4fb9a306bce9e342982`) y https://github.com/SkyTNT/anime-segmentation
- Licencia: Apache-2.0.
- EITOX lo descarga una sola vez, con permiso del usuario, y comprueba su SHA-256 (`f15622d853e8260172812b657053460e20806f04b9e05147d49af7bed31a6e99`). Las imágenes del usuario nunca se envían: el modelo se ejecuta en local.
