import { element, tagDot } from './dom.js';

export function navItem({ key, label, count, color, warning = false, current, onSelect }) {
  return element('button', {
    type: 'button',
    class: 'nav-item',
    'aria-current': current ? 'page' : null,
    'data-key': `nav-${key}`,
    onclick: onSelect
  },
    color ? tagDot(color) : null,
    element('span', { class: 'nav-label', title: label }, label),
    element('span', { class: warning ? 'nav-count warning' : 'nav-count' }, String(count)));
}
