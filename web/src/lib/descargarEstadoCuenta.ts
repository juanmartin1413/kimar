import { jsPDF } from 'jspdf'
import { brandPdf as color } from './brandPdf'
import { kimarContact } from './contact'
import { formatFecha, formatPesoFiscal as pesos } from './format'
import { prepararEstadoCuenta, type EstadoCuenta } from './estadoCuentaPdf'

async function logo() {
  const imagen = new Image()
  imagen.src = '/logoLangoBackground.png'
  await imagen.decode()
  const canvas = document.createElement('canvas')
  canvas.width = canvas.height = 180
  const ctx = canvas.getContext('2d')!
  ctx.beginPath()
  ctx.arc(90, 90, 90, 0, Math.PI * 2)
  ctx.clip()
  ctx.drawImage(imagen, 0, 0, 180, 180)
  return canvas.toDataURL()
}

export function crearPdf(datos: ReturnType<typeof prepararEstadoCuenta>, imagen?: string) {
  const { cliente, direccion, fecha, filas, saldoTotal, saldoAFavor, pendienteRecepcion, proximoVence } = datos
  const pdf = new jsPDF({ format: 'a4' })
  pdf.setProperties({ title: 'Estado de cuenta - ' + cliente.nombre })
  const contacto = [cliente.telefono1 && 'Tel: ' + cliente.telefono1, cliente.cuit && 'CUIT: ' + cliente.cuit].filter(Boolean)
  const clienteTexto = [cliente.nombre, direccion, contacto.join('     ')].filter(Boolean).join('\n')
  pdf.setFont('helvetica', 'bold').setFontSize(9).setTextColor(color.navy)
  const lineas = pdf.splitTextToSize(clienteTexto, 184)
  pdf.text(lineas, 13, 35)
  const inicio = 38 + lineas.length * 4
  const fin = 271
  const verde = '#17644e'
  function texto(valor: string, x: number, y: number, tam: number, negrita = false, tinta: string = color.navy, ancho = 0) {
    pdf.setFont('helvetica', negrita ? 'bold' : 'normal').setFontSize(tam).setTextColor(tinta)
    if (ancho && pdf.getTextWidth(valor) > ancho) pdf.setFontSize(tam * ancho / pdf.getTextWidth(valor))
    pdf.text(valor, x, y, { align: ancho ? 'right' : 'left' })
  }

  function encabezado(top: number) {
    pdf.setFillColor(color.navy).rect(10, top, 190, 9, 'F')
    pdf.setFillColor(color.gold).rect(10, top + 9, 190, 0.8, 'F')
    texto('FECHA', 13, top + 5.8, 7.5, true, '#ffffff')
    texto('OPERACIÓN', 35, top + 5.8, 7.5, true, '#ffffff')
    texto('VENCE', 105, top + 5.8, 7.5, true, '#ffffff')
    texto('IMPORTE ORIGINAL', 162, top + 5.8, 7.5, true, '#ffffff', 32)
    texto('SALDO PENDIENTE', 197, top + 5.8, 7.5, true, '#ffffff', 33)
    return top + 10
  }

  let y = encabezado(inicio)
  for (const fila of filas) {
    const parcial = fila.pagos.length > 0
    const referencias: string[] = pdf.setFont('helvetica', 'bold').setFontSize(9).splitTextToSize(fila.referencia, 67)
    const conceptos: string[] = pdf.setFont('helvetica', 'normal').setFontSize(8.5).splitTextToSize(fila.concepto, 120)
    const base = 9 + 4 * referencias.length
    const alto = base + 4 * conceptos.length + 7 * fila.pagos.length
    // Mantener la operación completa si cabe en una página nueva.
    if (y + (alto <= fin - 43 ? alto : base + 4 + (parcial ? 7 : 0)) > fin) {
      pdf.addPage()
      y = encabezado(33)
    }
    function fondo(h: number) {
      if (!parcial) return
      pdf.setFillColor(color.rowAlt).rect(10, y, 190, h, 'F')
      pdf.setFillColor(color.gold).rect(10, y, 0.8, h, 'F')
    }
    function continuar(h: number) {
      if (y + h <= fin) return
      pdf.addPage()
      y = encabezado(33)
      fondo(9)
      texto(fila.referencia + ' · ' + fila.fecha + ' (continuación)', 13, y + 6, 8, true)
      y += 9
    }
    fondo(base - 3)
    texto(fila.fecha, 13, y + 6.5, 8.5)
    referencias.forEach((ref, i) => texto(ref, 35, y + 6.5 + i * 4, 9, true))
    texto(fila.vence, 105, y + 6.5, 8.5)
    texto(fila.original, 162, y + 6.5, 9, false, color.navy, 32)
    texto(fila.saldo, 197, y + 6.5, 10, true, color.navy, 33)
    y += base - 3
    conceptos.forEach((linea, i) => {
      continuar(4)
      fondo(4)
      texto(linea, 35, y + 2.4, 8.5, false, '#475b5d')
      if (!i) texto(fila.estado, 197, y + 2.4, 7.5, true, parcial ? '#8c590c' : '#526b6a', 33)
      y += 4
    })
    for (const [i, pago] of fila.pagos.entries()) {
      continuar(7)
      fondo(7)
      if (!i) pdf.setDrawColor('#dedace').setLineWidth(0.2).line(35, y + 0.6, 162, y + 0.6)
      pdf.setDrawColor('#739588').setLineWidth(0.35).line(36, y + 0.6, 36, y + 4.2).line(36, y + 4.2, 39, y + 4.2)
      texto(pago.texto, 41, y + 5.4, 8.5, false, verde)
      texto(pago.importe, 162, y + 5.4, 9, true, verde, 32)
      y += 7
    }
    fondo(3)
    y += 3
    pdf.setDrawColor('#d6dfdd').setLineWidth(0.2).line(10, y, 200, y)
  }
  if (y + 46 > fin) {
    pdf.addPage()
    y = 33
  } else y += 5
  pdf.setFillColor('#f0f5f4').rect(10, y, 190, 18, 'F')
  pdf.setDrawColor(color.navy).setLineWidth(0.6).line(10, y, 200, y)
  texto('OPERACIONES PENDIENTES', 13, y + 6, 7, true, '#526b6a')
  texto(String(filas.length), 13, y + 13, 11, true)
  texto('PRÓXIMO VENCIMIENTO', 79, y + 6, 7, true, '#526b6a')
  texto(proximoVence ? formatFecha(proximoVence) : '—', 79, y + 13, 11, true)
  texto('Saldo neto', 197, y + 6, 8, true, color.navy, 55)
  texto(pesos(saldoTotal - saldoAFavor), 197, y + 13, 15, true, color.navy, 55)
  y += 18
  for (const [nombre, valor] of [
    ['Saldo pendiente', pesos(saldoTotal)],
    ['Saldo a favor disponible', pesos(saldoAFavor)],
    ['Recepciones pendientes de confirmación (no descontadas)', pesos(pendienteRecepcion)],
  ]) {
    texto(nombre, 13, y + 5, 8)
    texto(valor, 197, y + 5, 8, true, color.navy, 55)
    y += 7
    pdf.setDrawColor('#d6dfdd').setLineWidth(0.2).line(10, y, 200, y)
  }
  const paginas = pdf.getNumberOfPages()
  for (let i = 1; i <= paginas; i++) {
    pdf.setPage(i)
    if (imagen) pdf.addImage(imagen, 'PNG', 10, 6, 17, 17, 'logo', 'FAST')
    pdf.setTextColor(color.navy).setFont('times', 'bold').setFontSize(17).text('K I M A R', 31, 15)
    pdf.setFontSize(7).setTextColor(color.gold).text('MARISCOS PREMIUM', 31, 19)
    pdf.setFont('helvetica', 'bold').setTextColor(color.navy).setFontSize(12).text('ESTADO DE CUENTA', 200, 13, { align: 'right' })
    pdf.setFont('helvetica', 'normal').setFontSize(8).text(formatFecha(fecha), 200, 19, { align: 'right' })
    pdf.setFillColor(color.navy).rect(10, 26, 190, 1.5, 'F')
    pdf.setDrawColor(color.gold).line(10, 277, 200, 277)
    pdf.text(`KIMAR   ·   ${kimarContact.telefonoAdmin} (Adm.)   ·   ${kimarContact.emailAdmin}`, 10, 282)
    pdf.text(`${i} / ${paginas}`, 200, 282, { align: 'right' })
    pdf.setFontSize(7).text('Este documento refleja el estado de la cuenta corriente al momento de su emisión. Si usted realizó un pago que aún no se encuentra registrado, le solicitamos remitir el comprobante a nuestra Oficina de Administración.', 10, 287, { maxWidth: 190 })
  }
  return pdf
}

export async function descargarEstadoCuenta(estado: EstadoCuenta) {
  const datos = prepararEstadoCuenta(estado)
  const imagen = await logo().catch(() => undefined)
  const nombre = datos.cliente.nombre.replace(/[^\p{L}\p{N} ._-]/gu, '-').slice(0, 90)
  crearPdf(datos, imagen).save(`Estado de cuenta - ${nombre} - ${datos.fecha}.pdf`)
}
