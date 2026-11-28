
using System;                              
using System.Collections.Generic;         
using Microsoft.AspNetCore.Mvc;            
using Microsoft.AspNetCore.Mvc.RazorPages; 
using Microsoft.Data.SqlClient;            

namespace PracticaRepasoSegundoParcialCarlos.Pages
{
    
    public class IndexModel : PageModel
    {
      
        // MENSAJE PARA EL USUARIO
        // [TempData] guarda el valor durante UNA redirección.
        // Por qué Después de insertar/borrar hace RedirectToPage
        // (patrón Post-Redirect-Get) para que al recargar la página (F5)
        // no se vuelva a enviar el formulario y se duplique el producto.
        // Sin [TempData], el mensaje se perdería en esa redirección.
        // El "?" indica que puede ser null (no siempre hay mensaje).
        
        [TempData]
        public string? MensajeSistema { get; set; }

       
        // CLASE PRODUCTO
        // Representa una fila de cualquiera de las 4 tablas.
        // Se usa para pasar los datos de SQL a la vista de forma ordenada.
        // Los = "" evitan valores null en los textos.
       
        public class producto
        {
            public string SKU { get; set; } = "";       // Código que genera la BD  (ABA-001)
            public string Nombre { get; set; } = "";
            public decimal Precio { get; set; }         // decimal porque es dinero (no usar double)
            public int Existencias { get; set; }
            public string Categoria { get; set; } = ""; // Para saber a qué tabla pertenece
        }

        // Lista con TODOS los productos de las 4 tablas.
        // La vista la recorre y la separa por categoría.
        public List<producto> Productos { get; set; } = new List<producto>();

        
        // Clave  = el texto que ve el usuario en la lista desplegable.
        // Valor  = el nombre REAL de la tabla en SQL Server.
        // Por qué 1) "Frutas y Verduras" tiene espacios, pero la tabla se llama "FrutasVerduras".
        //           2) SEGURIDAD: el nombre de la tabla no se puede pasar como parámetro (@),
        //              así que solo permitimos los nombres que están aquí. Si alguien
        //              manipula el formulario y manda otra cosa, no existe en el diccionario
        //              y se rechaza. Esto evita inyección SQL.
        // El orden aquí también define el orden de las secciones en la página.
        
        public Dictionary<string, string> Categorias { get; set; } = new Dictionary<string, string>
        {
            { "Abarrotes", "Abarrotes" },
            { "Lacteos", "Lacteos" },
            { "Frutas y Verduras", "FrutasVerduras" },
            { "Limpieza", "Limpieza" }
        };

        
        // CADENA DE CONEXIÓN
        // Server               = instancia de SQL Server (las \\ son para escapar la \ en C#)
        // Database             = la base de datos 
        // Trusted_Connection   = entra con tu usuario de Windows 
        // TrustServerCertificate = acepta el certificado local
        
        string connectionString = "Server=localhost\\SQLEXPRESS02;Database=SupermercadoDB;Trusted_Connection=true;TrustServerCertificate=true;";

        
        // OnGet: se ejecuta cuando el usuario ENTRA a la página (petición GET).
        // Solo carga el inventario para mostrarlo.
       
        public void OnGet()
        {
            CargarAlmacen();
        }

        
        // CargarAlmacen: lee los productos de las 4 tablas y llena la lista Productos.
      
        void CargarAlmacen()
        {
            Productos.Clear(); // Vacia la lista para no duplicar datos si se llama dos veces

            try // try/catch: si la BD no responde, muestra un mensaje en vez de que truene la página
            {
                // "using" cierra la conexión automáticamente al terminar, aunque haya error.
                // Por qué Las conexiones abiertas se acumulan y llegan a bloquear SQL Server.
                using (SqlConnection conexion = new SqlConnection(connectionString))
                {
                    conexion.Open();

                    // UNION ALL junta los resultados de las 4 tablas en una sola consulta
                    // (un solo viaje a la BD en lugar de 4).
                    // 'Abarrotes' AS Categoria agrega una columna fija para saber de qué tabla viene
                    // Las 4 SELECT deben tener las mismas columnas en el mismo orden.
                    string consulta = @"SELECT SKU, Nombre, 'Abarrotes' AS Categoria, Precio, Existencia FROM Abarrotes
                        UNION ALL SELECT SKU, Nombre, 'Lacteos' AS Categoria, Precio, Existencia FROM Lacteos
                        UNION ALL SELECT SKU, Nombre, 'Frutas y Verduras' AS Categoria, Precio, Existencia FROM FrutasVerduras
                        UNION ALL SELECT SKU, Nombre, 'Limpieza' AS Categoria, Precio, Existencia FROM Limpieza";

                    using (SqlCommand comando = new SqlCommand(consulta, conexion))
                    // ExecuteReader se usa cuando la consulta regresa VARIAS filas
                    using (SqlDataReader reader = comando.ExecuteReader())
                    {
                        // reader.Read() avanza fila por fila; regresa false cuando ya no hay más
                        while (reader.Read())
                        {
                            
                            // 0=SKU, 1=Nombre, 2=Categoria, 3=Precio, 4=Existencia
                            // Get* debe coincidir con el tipo en SQL (VARCHAR->String, DECIMAL->Decimal, INT->Int32)
                            Productos.Add(new producto
                            {
                                SKU = reader.GetString(0),
                                Nombre = reader.GetString(1),
                                Categoria = reader.GetString(2),
                                Precio = reader.GetDecimal(3),
                                Existencias = reader.GetInt32(4)
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                // ex.Message describe el error (ej. "no se encontró el servidor")
                MensajeSistema = $"Error al cargar el almacen: {ex.Message}";
            }
        }

      
        // OnPost: se ejecuta al presionar "Agregar Producto".
        // Los parámetros se llenan SOLOS gracias al "model binding":
        // ASP.NET busca en el formulario un campo con el mismo name
        // (name="nombre" -> nombre, name="precio" -> precio, etc.).
        // Por eso los name del HTML deben coincidir con estos nombres.
       
        public IActionResult OnPost(string nombre, decimal precio, int existencia, string categoria)
        {
            // VALIDACIÓN EN EL SERVIDOR
            // El HTML se puede saltar
            // así que el servidor siempre debe revisar.
            // TryGetValue revisa que la categoría exista en el diccionario y, si existe,
            // guarda el nombre real de la tabla en la variable "tabla".
            if (string.IsNullOrWhiteSpace(nombre) || precio <= 0 || existencia < 0 ||
                string.IsNullOrWhiteSpace(categoria) || !Categorias.TryGetValue(categoria, out string? tabla))
            {
                MensajeSistema = "Por favor, complete todos los campos correctamente.";
                return RedirectToPage("/Index");
            }

            try
            {
                using (SqlConnection conexion = new SqlConnection(connectionString))
                {
                    conexion.Open();

                    // {tabla} va dentro del texto porque SQL no acepta nombres de tabla como parámetro;
                    // es seguro porque solo puede ser un valor del diccionario.
                   
                    // @Nombre, @Precio, @Existencia son PARÁMETROS: evitan inyección SQL
                   
                    // SCOPE_IDENTITY() devuelve el Id que se acaba de insertar en ESTA operación,
                    // así recuperamos el SKU que la BD le asignó para mostrarlo al usuario.
                    string consulta = $@"INSERT INTO {tabla} (Nombre, Precio, Existencia)
                        VALUES (@Nombre, @Precio, @Existencia);
                        SELECT SKU FROM {tabla} WHERE Id = SCOPE_IDENTITY();";

                    using (SqlCommand comando = new SqlCommand(consulta, conexion))
                    {
                        // Trim() quita espacios al inicio y al final del nombre
                        comando.Parameters.AddWithValue("@Nombre", nombre.Trim());
                        comando.Parameters.AddWithValue("@Precio", precio);
                        comando.Parameters.AddWithValue("@Existencia", existencia);

                        // ExecuteScalar se usa cuando la consulta regresa UN SOLO valor ( el SKU).
                        // Convert.ToString en vez de (string) para que no truene si viene null.
                        string sku = Convert.ToString(comando.ExecuteScalar()) ?? "";
                        MensajeSistema = $"Producto agregado correctamente en {categoria}. SKU asignado: {sku}";
                    }
                }
            }
            catch (Exception ex)
            {
                MensajeSistema = $"Error al agregar el producto: {ex.Message}";
            }

            // Redirigijo a la misma página: se ejecuta OnGet, se recarga el inventario
            // (ya con el producto nuevo) y se muestra el mensaje guardado en TempData.
            return RedirectToPage("/Index");
        }

       
        // OnPostEliminar: se ejecuta al presionar "Eliminar" en una fila.
        // El nombre "OnPost" + "Eliminar" se conecta con asp-page-handler="Eliminar"
        // en la vista. Así una misma página puede tener varios formularios POST
        // distintos (agregar y eliminar) sin confundirse.
        // Recibe el SKU y la categoría desde los <input type="hidden"> de cada fila.
       
        public IActionResult OnPostEliminar(string sku, string categoria)
        {
            // Misma validación: la categoría debe existir para saber de qué tabla borrar
            if (string.IsNullOrWhiteSpace(sku) || string.IsNullOrWhiteSpace(categoria) ||
                !Categorias.TryGetValue(categoria, out string? tabla))
            {
                MensajeSistema = "No se pudo identificar el producto a eliminar.";
                return RedirectToPage("/Index");
            }

            try
            {
                using (SqlConnection conexion = new SqlConnection(connectionString))
                {
                    conexion.Open();

                    // Borra por SKU porque es el identificador visible y único del producto.
                    // El WHERE es obligatorio Sin él se borraría toda la tabla.
                    string consulta = $"DELETE FROM {tabla} WHERE SKU = @SKU";

                    using (SqlCommand comando = new SqlCommand(consulta, conexion))
                    {
                        comando.Parameters.AddWithValue("@SKU", sku);

                        // ExecuteNonQuery se usa para INSERT/UPDATE/DELETE: no regresa filas,
                        // regresa CUÁNTAS filas se afectaron. Si es 0, el producto ya no existía.
                        int filas = comando.ExecuteNonQuery();

                      
                        MensajeSistema = filas > 0
                            ? $"Producto {sku} eliminado correctamente."
                            : $"No se encontró el producto {sku}.";
                    }
                }
            }
            catch (Exception ex)
            {
                MensajeSistema = $"Error al eliminar el producto: {ex.Message}";
            }

            return RedirectToPage("/Index");
        }
    }
}