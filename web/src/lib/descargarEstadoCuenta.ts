import { jsPDF } from 'jspdf'
import { autoTable } from 'jspdf-autotable'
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
  let y = inicio
  autoTable(pdf, {
    startY: inicio, margin: { top: 33, bottom: 24, left: 10, right: 10 },
    head: [['FECHA', 'CONCEPTO', 'REMITO', 'FACTURA', 'SALDO', 'VENCE', 'ESTADO']],
    body: filas.flatMap(({ columnas, detalle }) => {
      // Un bloque por operación. Repetir la referencia si hay muchos pagos.
      const rows: import('jspdf-autotable').RowInput[] = [columnas]
      for (let k = 0; k < detalle.length; k += 25) {
        const ref = columnas[3] !== '—' ? 'FC ' + columnas[3] : columnas[2] !== '—' ? 'Rem. ' + columnas[2] : columnas[0]
        rows.push([{ colSpan: 7, content: ref + ' · ' + detalle.slice(k, k + 25).join('\n'),
          styles: { halign: 'left', textColor: color.carbon, fillColor: color.rowAlt,
            cellPadding: { left: 7, top: 1, bottom: 2, right: 2 } } }])
      }
      return rows
    }), rowPageBreak: 'avoid',
    styles: { fontSize: 7.5, cellPadding: 1.6, textColor: color.carbon, valign: 'middle' },
    headStyles: { fillColor: color.gold, textColor: color.navy },
    alternateRowStyles: { fillColor: color.rowAlt },
    columnStyles: {
      0: { cellWidth: 19 }, 2: { cellWidth: 24 }, 3: { cellWidth: 24 },
      4: { cellWidth: 28, halign: 'right', fontStyle: 'bold' },
      5: { cellWidth: 19 }, 6: { cellWidth: 18, textColor: '#b91c1c' },
    },
    didDrawPage: ({ cursor }) => { if (cursor) y = cursor.y + 6 },
  })
  if (y + 53 > 273) {
    pdf.addPage()
    y = 33
  }
  autoTable(pdf, {
    startY: y, margin: { left: 10, right: 10, bottom: 24, top: 33 },
    head: [['RESUMEN DE CUENTA', '']],
    body: [
      ['Operaciones pendientes', String(filas.length)],
      ['Próximo vencimiento', proximoVence ? formatFecha(proximoVence) : '—'],
      ['Saldo pendiente', pesos(saldoTotal)],
      ['Saldo a favor disponible', pesos(saldoAFavor)],
      ['Recepciones pendientes de confirmación (no descontadas)', pesos(pendienteRecepcion)],
      ['Saldo neto', pesos(saldoTotal - saldoAFavor)],
    ],
    styles: { fontSize: 9, cellPadding: 1.8 },
    headStyles: { fillColor: color.navy },
    alternateRowStyles: { fillColor: color.rowAlt },
    columnStyles: { 1: { halign: 'right', fontStyle: 'bold', textColor: color.navy } },
  })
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
