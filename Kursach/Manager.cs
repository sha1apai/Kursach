using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Data.SqlClient;
using System.Windows;
using System.Windows.Controls;

namespace Kursach
{
    internal class Manager
    {
        public static Frame MainFrame { get; set; }

        public static void ShowPersistenceError(string action, string entity, Exception exception)
        {
            var rootException = exception.GetBaseException();
            var sqlException = rootException as SqlException;
            string message;

            if (sqlException == null)
            {
                message = "Проверьте подключение к базе данных и введенные данные.\n\nПодробности: "
                    + rootException.Message;
            }
            else if (sqlException.Number == 2601 || sqlException.Number == 2627)
            {
                message = "Запись с таким идентификатором уже существует. Обновите список и попробуйте снова.";
            }
            else if (sqlException.Number == 547)
            {
                message = "Нарушено ограничение связи базы данных. Подробности SQL Server: "
                    + sqlException.Message;
            }
            else if (sqlException.Number == 515)
            {
                message = "Заполните все обязательные поля.";
            }
            else if (sqlException.Number == 2628 || sqlException.Number == 8152)
            {
                message = "Одно из значений длиннее допустимого. Проверьте введенные данные.";
            }
            else
            {
                message = "Проверьте подключение к базе данных и попробуйте снова.\n\nПодробности: "
                    + sqlException.Message;
            }

            MessageBox.Show("Не удалось " + action + " " + entity + ".\n\n" + message,
                "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

}
