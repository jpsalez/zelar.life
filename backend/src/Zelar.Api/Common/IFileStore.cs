namespace Zelar.Api.Common;

/// <summary>Arquivos dos pacientes. A chave é montada pelo servidor, como "pasta/arquivo", sem nomes.</summary>
public interface IFileStore
{
    Task SaveAsync(string key, byte[] content, CancellationToken cancellationToken);

    Stream OpenRead(string key);

    void Delete(string key);

    void DeleteFolder(string folder);
}

/// <summary>Disco local até haver hospedagem.</summary>
public class DiskFileStore(IConfiguration configuration, IHostEnvironment environment) : IFileStore
{
    private readonly string _root = Path.GetFullPath(configuration["Files:Path"]!, environment.ContentRootPath);

    public async Task SaveAsync(string key, byte[] content, CancellationToken cancellationToken)
    {
        var path = PathOf(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path, content, cancellationToken);
    }

    public Stream OpenRead(string key) => File.OpenRead(PathOf(key));

    public void Delete(string key)
    {
        var path = PathOf(key);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    public void DeleteFolder(string folder)
    {
        var path = PathOf(folder);
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    private string PathOf(string key) => Path.Combine(_root, key);
}
