import { Component, ViewEncapsulation, computed, inject, input } from '@angular/core';
import { Router } from '@angular/router';
import DOMPurify from 'dompurify';
import { marked } from 'marked';
import { BrainNoteRef } from './brain.service';

// El contenido es texto externo: sin imágenes (avisarían a un servidor ajeno), formularios ni estilos
const purify = DOMPurify();
purify.addHook('afterSanitizeAttributes', node => {
  const href = node.tagName === 'A' ? node.getAttribute('href') : null;
  if (href && /^https?:/i.test(href)) {
    node.setAttribute('target', '_blank');
    node.setAttribute('rel', 'noopener noreferrer');
  }
});

export function renderMarkdown(content: string, links: BrainNoteRef[] = []): string {
  const body = content.replace(/^---\r?\n[\s\S]*?\r?\n---\r?\n?/, '');
  // [[nota|texto]] → enlace interno si la nota está en el cerebro
  const linked = body.replace(/\[\[([^\]|#]+)(?:#[^\]|]*)?(?:\|([^\]]+))?\]\]/g, (_, target: string, label?: string) => {
    const found = links.find(l => l.title === target.trim());
    const text = (label ?? target).trim().replace(/[[\]]/g, '');
    return found ? `[${text}](/brain/note?path=${encodeURIComponent(found.path)})` : text;
  });
  return purify.sanitize(marked.parse(linked, { async: false }), {
    FORBID_TAGS: ['img', 'style', 'form', 'button', 'textarea', 'select', 'video', 'audio', 'iframe', 'svg'],
    FORBID_ATTR: ['style', 'id', 'class'],
    ADD_ATTR: ['target']
  });
}

/** Markdown ya saneado; los enlaces entre notas navegan dentro de la app. */
@Component({
  selector: 'app-markdown',
  template: `<div class="markdown" [innerHTML]="html()" (click)="navigate($event)"></div>`,
  encapsulation: ViewEncapsulation.None,
  styles: `
    app-markdown { display: block; min-width: 0; }
    .markdown { overflow-wrap: anywhere; font: 400 15px / 1.5 var(--tb-font); }
    .markdown > :first-child { margin-top: 0; }
    .markdown > :last-child { margin-bottom: 0; }
    .markdown h1 { font-size: 20px; } .markdown h2 { font-size: 17px; } .markdown h3 { font-size: 15px; }
    .markdown ul, .markdown ol { padding-left: 20px; }
    .markdown a { color: var(--tb-accent); }
    .markdown pre { overflow-x: auto; padding: 10px; border-radius: 10px; background: var(--tb-fill); }
    .markdown table { display: block; overflow-x: auto; border-collapse: collapse; }
    .markdown th, .markdown td { padding: 4px 8px; border: 1px solid var(--tb-separator); overflow-wrap: normal; }
  `
})
export class MarkdownComponent {
  readonly content = input.required<string>();
  readonly links = input<BrainNoteRef[]>([]);
  private readonly router = inject(Router);

  protected readonly html = computed(() => renderMarkdown(this.content(), this.links()));

  protected navigate(event: MouseEvent): void {
    const anchor = (event.target as Element).closest('a');
    const href = anchor?.getAttribute('href');
    if (!href || /^(https?|mailto):/i.test(href)) return;
    event.preventDefault();
    // Solo rutas del propio cerebro; el resto de enlaces relativos de una nota no llevan a ningún sitio
    if (href.startsWith('/brain/note?')) void this.router.navigateByUrl(href);
  }
}
