using MassTransit;

namespace Musify.Infrastructure.MassTransit.Activities.Pictures
{
    /// <summary>The file names of the sizes that the previous activities of the workflow created.</summary>
    sealed record ResizedPictures(string SmallName, string MediumName, string LargeName)
    {
        public static ResizedPictures Read(
            ExecuteContext context,
            string smallVariable,
            string mediumVariable,
            string largeVariable) =>
            new ResizedPictures(
                ReadName(context, smallVariable),
                ReadName(context, mediumVariable),
                ReadName(context, largeVariable));

        static string ReadName(ExecuteContext context, string variable)
        {
            var path = context.GetVariable<string>(variable);
            ArgumentNullException.ThrowIfNull(path, variable);

            return Path.GetFileName(path);
        }
    }
}
