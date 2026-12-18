using JAXBase.Core;
using JAXBase.XBase;

namespace JAXBase.Executor
{
    internal class JAXBase_Executor_K
    {

        /* TODO NOW
         * 
         * 
         */
        public static async Task<string> Keyboard(JAXBase_Executor jbe, ExecutorCodes eCodes)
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
