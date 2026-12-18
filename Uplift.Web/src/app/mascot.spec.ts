import { TestBed } from '@angular/core/testing';
import { Mascot } from './mascot';
import type { Accessory } from './dashboard';

it('previews all six accessories, replacing only the matching slot and keeping saved items', () => {
  const fixture = TestBed.createComponent(Mascot);
  const slots = {
    sunhat: 'head',
    crown: 'head',
    glasses: 'eyes',
    shades: 'eyes',
    scarf: 'neck',
    bow: 'neck',
  } as const;
  const items: Accessory[] = (Object.keys(slots) as Accessory['code'][]).map((code) => ({
    code,
    name: code,
    slot: slots[code],
    price: 4,
    owned: true,
    equipped: ['sunhat', 'glasses', 'scarf'].includes(code),
  }));
  fixture.componentRef.setInput('items', items);
  const views = new Set<string>();
  for (const item of items) {
    fixture.componentRef.setInput('preview', item);
    fixture.detectChanges();
    const worn = fixture.componentInstance.outfit();
    expect(worn.size).toBe(3);
    expect(worn.has(item.code)).toBe(true);
    expect([...worn].map((code) => slots[code]).sort()).toEqual(['eyes', 'head', 'neck']);
    views.add(fixture.nativeElement.querySelector('svg').innerHTML);
  }
  expect(views.size).toBe(4);
  fixture.componentRef.setInput('preview', undefined);
  fixture.detectChanges();
  expect(fixture.componentInstance.outfit()).toEqual(new Set(['sunhat', 'glasses', 'scarf']));
});
