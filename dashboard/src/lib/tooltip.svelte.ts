// Спільна підказка для всіх графіків: один елемент на сторінку
export const tooltip = $state({ visible: false, x: 0, y: 0, lines: [] as string[] });

export function showTip(event: MouseEvent, lines: string[]) {
  tooltip.lines = lines;
  // Біля правого краю — ліворуч від курсора
  tooltip.x = event.clientX + 240 > window.innerWidth ? event.clientX - 250 : event.clientX + 14;
  tooltip.y = event.clientY + 14;
  tooltip.visible = true;
}

export function hideTip() {
  tooltip.visible = false;
}
