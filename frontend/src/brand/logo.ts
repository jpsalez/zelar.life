// A marca do Zelar, em traço fino: a casa (o "lar"), a vovó de vestido e
// coque e o vovô careca e de bengala de mãos dadas, e um coração de balão
// amarrado no telhado. Coordenadas numa grade 96x96.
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

export const LOGO_BALLOON = {
  string: 'M76 28 C76 31 72 30 72 33 C72 35.2 69.6 34.2 68.6 31.4',
  knot: 'M74.5 28 L76 25.4 L77.5 28 Z',
  heart:
    'M76 26 C68 21 66.5 15 70 12 C72.6 9.8 75.2 11 76 13 C76.8 11 79.4 9.8 82 12 C85.5 15 84 21 76 26 Z',
  shine: { x: 72.4, y: 15.2, rx: 1.6, ry: 2.6, angle: -32 },
}
