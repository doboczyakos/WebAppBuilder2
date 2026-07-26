var Validator = function ()
{
    Validator.prototype.required = function (value, initialValue)
    {
        if (typeof (value) == "undefined" || value == null)
            return false;

        if (typeof (value) == "string")
        {
            return value != null && value.trim().length > 0;
        }

        if (value && typeof (value.constructor) == "function" && value.constructor.name == "Array")
        {
            return value.length > 0;
        }

        if (typeof (initialValue) == "undefined" || initialValue == null)
            return true;

        return value != initialValue;
    };

    Validator.prototype.length = function (value, maxLength, minLength)
    {
        try
        {
            var valueLength = value.toString().length;

            return (!isFinite(maxLength) || maxLength == null || valueLength <= maxLength) && (!isFinite(minLength) || minLength == null || valueLength >= minLength);
        }
        catch (e)
        {
            return true;
        }
    }

    Validator.prototype.compare = function (value, compareOperator, valueToCompare)
    {
        if (value == null)
            return true;

        if (valueToCompare == null)
        {
            if (compareOperator == CompareOperator.In || compareOperator == CompareOperator.Equal)
                return false;
            return true;
        }

        value = value.valueOf();
        valueToCompare = valueToCompare.valueOf();

        switch (compareOperator)
        {
            case CompareOperator.Equal:
                return value == valueToCompare;

            case CompareOperator.NotEqual:
                return value != valueToCompare;

            case CompareOperator.LessThan:
                return value < valueToCompare;

            case CompareOperator.LessThanEqual:
                return value <= valueToCompare;

            case CompareOperator.GreaterThan:
                return value > valueToCompare;

            case CompareOperator.GreaterThanEqual:
                return value >= valueToCompare;

            case CompareOperator.In:
                for (var i = 0; i < valueToCompare.length; i++)
                    if (value == valueToCompare[i])
                        return true;
                return false;

            case CompareOperator.NotIn:
                for (var i = 0; i < valueToCompare.length; i++)
                    if (value == valueToCompare[i])
                        return false;
                return true;

            case CompareOperator.Contains:
                return (value.indexOf(valueToCompare) != -1);

            case CompareOperator.StartsWith:
                return (value.indexOf(valueToCompare) == 0);

            case CompareOperator.EndsWith:
                return (value.indexOf(valueToCompare) == value.length - valueToCompare.length);
        }

        return false;
    };

    Validator.prototype.regEx = function (value, expression)
    {
        var exp = new RegExp(expression);
        return exp.test(value);
    };

    Validator.prototype.isListItemValid = function (value, items, filter)
    {
        if (value instanceof Array)
        {
            for (var i = 0; i < value.length; i++)
            {
                if (!this.isListItemValid(value[i], items, filter))
                    return false;
            }
            return true;
        }

        for (var i = 0; i < items.length; i++)
        {
            if (items[i].items && items[i].items.length > 0 && this.isListItemValid(value, items[i].items, filter))
                return true;

            if (items[i] && (!filter || filter(items[i])) && (typeof(value) == 'boolean' && (items[i].Value || items[i].value || '').toLowerCase() == ('' + (value || '')).toLowerCase() || (items[i].Value || items[i].value) == '' + value))
                return true;
        }
        return false;
    };
};
