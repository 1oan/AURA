namespace Aura.Application.Common.Interfaces;

public interface ITextEmbedder
{
    Task<float[]> EmbedAsync(string text, CancellationToken cancellationToken);
}
