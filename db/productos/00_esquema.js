// =========================================================
// MS Productos · MongoDB · libreria_productos (US-175)
// Esquema idempotente con identificadores ObjectId puros.
// El servicio productos-db-init ejecuta los scripts de inicio.
//
// El histórico de costos se almacena embebido en el producto.
// MongoDB funciona como replica set para permitir transacciones
// de varios documentos en las operaciones de la saga.
// =========================================================

const base = db.getSiblingDB('libreria_productos');

const colecciones = [
  'categorias',
  'marcas',
  'productos',
  'contadores',
  'movimientosStock'
];
const existentes = base.getCollectionNames();

for (const nombre of colecciones) {
  if (!existentes.includes(nombre)) {
    base.createCollection(nombre);
  }
}

// MongoDB crea automáticamente el índice único de _id.

// Categorías
base.categorias.createIndex(
  { nombre: 1 },
  { unique: true, name: 'UQ_categorias_nombre' }
);

base.categorias.createIndex(
  { codigo: 1 },
  { unique: true, name: 'UQ_categorias_codigo' }
);

// Marcas
base.marcas.createIndex(
  { nombre: 1 },
  { unique: true, name: 'UQ_marcas_nombre' }
);

// Productos: referencias embebidas con Id puro.
base.productos.createIndex(
  { 'categoria.id': 1 },
  { name: 'IX_productos_categoria' }
);

base.productos.createIndex(
  { 'marca.id': 1 },
  { name: 'IX_productos_marca' }
);

// Se conserva la restricción de nombres únicos.
if (base.productos.getIndexes().some(
    indice => indice.name === 'IX_productos_nombre')) {
  base.productos.dropIndex('IX_productos_nombre');
}

base.productos.createIndex(
  { nombre: 1 },
  { unique: true, name: 'UQ_productos_nombre' }
);

base.productos.createIndex(
  { estado: 1, nombre: 1 },
  { name: 'IX_productos_estado_nombre' }
);

// US-153: bitácora transaccional de movimientos de stock.
base.movimientosStock.createIndex(
  { ventaId: 1, fecha: 1 },
  { name: 'IX_movimientosStock_venta_fecha' }
);

base.movimientosStock.createIndex(
  { messageId: 1 },
  { name: 'IX_movimientosStock_messageId' }
);

print('libreria_productos: colecciones e índices listos.');
