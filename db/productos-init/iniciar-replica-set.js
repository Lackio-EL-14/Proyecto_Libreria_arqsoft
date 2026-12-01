// =========================================================
// MS Productos · MongoDB · inicio del replica set rs0 (US-141)
// Lo ejecuta la tarea productos-db-init de docker-compose.yml. Idempotente:
// si el replica set ya existe, solo espera a que haya primario.
//
// El miembro se anuncia como localhost:27017 porque los microservicios corren
// en el host y usan ese nombre (cadena con replicaSet=rs0). Dentro de la red de
// Docker hay que conectarse con directConnection=true.
// =========================================================

function replicaSetIniciado() {
  try {
    return rs.status().ok === 1;
  } catch (error) {
    // NotYetInitialized (94): todavía no se ejecutó rs.initiate().
    if (error.code === 94) {
      return false;
    }
    throw error;
  }
}

if (replicaSetIniciado()) {
  print('El replica set rs0 ya estaba iniciado.');
} else {
  rs.initiate({ _id: 'rs0', members: [{ _id: 0, host: 'localhost:27017' }] });
  print('Replica set rs0 iniciado.');
}

// Con un solo nodo, la elección tarda unos segundos.
const limite = Date.now() + 60000;
while (!db.hello().isWritablePrimary) {
  if (Date.now() > limite) {
    print('El replica set rs0 no eligió primario en 60 s.');
    quit(1);
  }
  sleep(1000);
}

print('Listo: rs0 tiene primario (' + db.hello().me + ').');
