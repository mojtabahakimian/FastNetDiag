namespace FastNetDiag.Remediation;

public interface IRemediationAction
{
    Task<string> ExecuteAsync(CancellationToken token);
}
