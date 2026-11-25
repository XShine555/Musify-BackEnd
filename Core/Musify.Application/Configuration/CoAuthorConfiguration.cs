using System.ComponentModel.DataAnnotations;

namespace Musify.Application.Configuration
{
    public class CoAuthorConfiguration
    {
        public const string SectionName = "CoAuthor";

        [Range(1, 100)]
        public int MaximumPerResource { get; set; } = 10;
    }
}
