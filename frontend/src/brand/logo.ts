// A marca do Zelar, em traço fino: a casa (o "lar"), a vovó de vestido e
// coque e o vovô careca e de bengala de mãos dadas, e a luz acesa
// no sótão. Coordenadas numa grade 96x96.
// O public/favicon.svg repete as cores da paleta e deve acompanhá-la.
export const LOGO_SIZE = 96
export const LOGO_STROKE_WIDTH = 2.6

export const LOGO_LINES = [
  'M10 46 L48 14 L86 46', // telhado
  'M23 35.1 V22 H30 V29.2', // chaminé
  'M18 39.3 V82 M78 39.3 V82', // paredes
  'M8 82 H88', // chão
  'M33 60 Q38 57.5 43 60 L46.5 80 Q46.5 82 44.5 82 L31.5 82 Q29.5 82 29.5 80 Z', // vestido da vovó
  'M32.8 50.1 A3 3 0 1 1 36.1 46.8', // coque da vovó
  'M52 61 Q58 58.5 64 61 L65 80 Q65 82 63 82 L53 82 Q51 82 51 80 Z', // paletó do vovô
  'M42.5 62.5 Q46 66 48.5 68 Q50.5 66 52.8 62.5', // mãos dadas
  'M63.5 62.5 Q66.5 65.5 68 68.5', // braço do vovô
  'M68 68.5 Q68 64.5 71 64.5 Q73.5 64.5 73.5 67 V82', // bengala
]

export const LOGO_HEADS = [
  { x: 38, y: 52, r: 5.5 }, // vovó
  { x: 58, y: 52.5, r: 5.5 }, // vovô
]

export const LOGO_LIGHT = { x: 48, y: 34, r: 9 }
