using JAXBase.Core;
using JAXBase.XBase;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace JAXBase.Executor
{
    internal class JAXBase_Executor_H
    {
        /* TODO
         * 
         * HELP
         * 
         */
        public static async Task<string> Help(JAXBase_Executor jbe, ExecutorCodes eCodes)
        {
            string result = string.Empty;

            try
            {
            }
            catch (Exception ex)
            {
                await AppErrorHandling.HandleException(System.Reflection.MethodBase.GetCurrentMethod()!.Name, ex.Message);
            }

            return result;
        }

    }
}
