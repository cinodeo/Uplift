import type { Species } from './dashboard';
export const flowerNotes: Record<
  Species,
  { name: string; message: string; fact: string; source: string }
> = {
  lotus: {
    name: 'Lotus',
    message:
      'You can rise beautifully from a difficult beginning. This payment is one small part of the life you’re growing.',
    fact: 'A lotus anchors itself in mud and lifts its flowers above the water.',
    source: 'nelumbo-nucifera',
  },
  sunflower: {
    name: 'Sunflower',
    message:
      'Even tall flowers lean on something. You’re allowed to ask for support while you work through debt.',
    fact: 'Tall sunflowers sometimes need a stake to help them stand up to the wind.',
    source: 'helianthus-annuus',
  },
  'morning-glory': {
    name: 'Morning glory',
    message:
      'A hard month doesn’t close the door on tomorrow. Today you found a way to begin again.',
    fact: 'Common morning glory opens its trumpet-shaped flowers in the morning and closes them in the afternoon.',
    source: 'ipomoea-purpurea',
  },
  hibiscus: {
    name: 'Hibiscus',
    message:
      'The moment you made this payment may have passed quickly. The effort it took still matters.',
    fact: 'A Chinese hibiscus flower often lasts just one day.',
    source: 'hibiscus-rosa-sinensis',
  },
  lavender: {
    name: 'Lavender',
    message:
      'You deserve room to breathe, even with a balance left to pay. Take a moment to notice what you’ve done.',
    fact: 'English lavender carries its fragrance in its leaves and dried seed heads as well as its flowers.',
    source: 'lavandula-angustifolia',
  },
  dandelion: {
    name: 'Dandelion',
    message:
      'Progress can be hard to see from the surface. Every honest step you take is worth recognizing.',
    fact: 'A dandelion’s long root can loosen compacted soil.',
    source: 'taraxacum-officinale',
  },
};
