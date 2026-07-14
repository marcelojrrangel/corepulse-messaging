using System;
using CorePulse.Exceptions;

namespace CorePulse.Pipeline
{
    public enum ExceptionCategory
    {
        Transient,
        Poison,
        Business
    }

    public interface IExceptionClassifier
    {
        ExceptionCategory Classify(Exception exception);
    }

    public sealed class DefaultExceptionClassifier : IExceptionClassifier
    {
        public ExceptionCategory Classify(Exception exception) => exception switch
        {
            PoisonMessageException => ExceptionCategory.Poison,
            BusinessDomainException => ExceptionCategory.Business,
            TransientMessagingException => ExceptionCategory.Transient,
            _ => ExceptionCategory.Transient
        };
    }
}
