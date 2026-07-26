class DataBoundForm {
    static initialize = async function (params) {
        const $form = params.$form;
        const getModelUrl = params.getModelUrl;

        let model = {};

        if (getModelUrl) {
            const getModelResponse = await fetch(getModelUrl);
            model = ModelUtils.parseDates(await getModelResponse.json());
        }

        const dataBoundForm = new DataBoundForm($form, model, params.cultureInfo, params.ruler);

        await dataBoundForm.runRuler();

        const formElements = $form.find("[name]");
        for (let i = 0; i < formElements.length; i++) {
            dataBoundForm.transformFormElementByDataType(formElements[i]);
            dataBoundForm.bindFieldModelToFormElement(formElements[i]);
        }
        const transformedFormElements = $form.find("[name]");
        for (let i = 0; i < transformedFormElements.length; i++) {
            dataBoundForm.bindModelToFormElement(transformedFormElements[i]);
            dataBoundForm.initializeFormElementDataBinding(transformedFormElements[i]);
        }

        Date.prototype.toJSON = function () {
            const timeZoneOffset = -1 * this.getTimezoneOffset();
            return this.getFullYear().toString().padStart(4, "0") + "-" + (this.getMonth() + 1).toString().padStart(2, "0") + "-" + this.getDate().toString().padStart(2, "0") + "T"
                + this.getHours().toString().padStart(2, "0") + ":" + this.getMinutes().toString().padStart(2, "0") + ":" + this.getSeconds().toString().padStart(2, "0") + ".0000000"
                + (timeZoneOffset == 0 ? "Z" : (timeZoneOffset > 0 ? "+" : "-") + (Math.abs(timeZoneOffset) / 60).toString().padStart(2, "0") + ":" + (timeZoneOffset % 60).toString().padStart(2, "0"));
        }
        $form.submit(async (event) => {
            event.preventDefault();
            await fetch($form.attr("action"), {
                body: JSON.stringify(dataBoundForm.model),
                headers: {
                    "Content-Type": "application/json",
                },
                method: "POST"
            });
        });

        $form.show();
    }

    constructor($form, model, cultureInfo, rulerParams) {
        this.$form = $form;
        this.model = model;
        this.cultureInfo = cultureInfo;
        if (typeof (rulerParams.rulesCtor) == "function") {
            this.ruler = new RuLeR(new rulerParams.rulesCtor(), { CallbackUrl: rulerParams.callbackUrl }, true, 10000);
        }
        this.errorModel = {};
        this.fieldModel = {};
    }

    bindModelsToForm() {
        const formElements = this.$form.find("[name]");
        for (let i = 0; i < formElements.length; i++) {
            this.bindFieldModelToFormElement(formElements[i]);
        }
        const transformedFormElements = this.$form.find("[name]");
        for (let i = 0; i < transformedFormElements.length; i++) {
            this.bindModelToFormElement(transformedFormElements[i]);
            this.bindErrorModelToFormElement(transformedFormElements[i]);
        }
    }

    bindModelToFormElement(formElement) {
        const $formElement = $(formElement);
        let modelValue = ModelUtils.evaluateFieldValue(this.model, formElement.name);
        const dataType = $formElement.attr("data-type");
        const cultureInfo = this.cultureInfo;

        let value = modelValue;
        if (modelValue) {
            switch (dataType) {
                case "Date":
                    value = formatDateTime(modelValue);
                    break;
                case "DateTime":
                    value = formatDateTime(modelValue, true);
                    break;
                case "Float":
                    value = modelValue.toString().replace(".", cultureInfo.NumberDecimalSeparator);
                    break;
            }
        }

        $formElement.val(value);

        function formatDateTime(dateTime, hasTime) {
            let formattedDate = cultureInfo.ShortDatePattern;
            formattedDate = formattedDate
                .replace("yyyy", dateTime.getFullYear().toString().padStart(4, "0"))
                .replace("yy", dateTime.getFullYear().toString().padStart(4, "0").substring(2, 4))
                .replace("MM", (dateTime.getMonth() + 1).toString().padStart(2, "0"))
                .replace("M", dateTime.getMonth() + 1)
                .replace("dd", dateTime.getDate().toString().padStart(2, "0"))
                .replace("d", dateTime.getDate());

            if (hasTime)
                return formattedDate + " " + formatTime(dateTime);

            return formattedDate;
        }

        function formatTime(time) {
            let formattedTime = cultureInfo.LongTimePattern;
            formattedTime = formattedTime
                .replace("HH", time.getHours().toString().padStart(2, "0"))
                .replace("H", time.getHours())
                .replace("mm", time.getMinutes().toString().padStart(2, "0"))
                .replace("m", time.getMinutes())
                .replace("ss", time.getSeconds().toString().padStart(2, "0"))
                .replace("s", time.getSeconds());
            return formattedTime;
        }
    }

    bindFieldModelToFormElement(formElement) {
        const $formElement = $(formElement);
        const fieldModel = this.fieldModel[formElement.name];
        if (fieldModel) {
            const $formElementContainer = $formElement.closest(".form-group");
            if (fieldModel.visible)
                $formElementContainer.show();
            else
                $formElementContainer.hide();

            $formElement.prop("disabled", !fieldModel.editable);

            if (fieldModel.list) {
                if (formElement.tagName.toUpperCase() == "SELECT")
                    this.updateOptions($formElement, fieldModel.list, fieldModel.listNullable);
                else
                    this.transformInputToSelect($formElement, fieldModel.list, fieldModel.listNullable);
            }
            else if (formElement.tagName.toUpperCase() == "SELECT")
                this.transformSelectToInput($formElement);
        }
    }

    bindErrorModelToFormElement(formElement) {
        const $formElement = $(formElement);
        const errorModel = this.errorModel[formElement.name];
        if (errorModel && errorModel.length > 0) {
            $formElement.addClass("is-invalid");
            const $formElementContainer = $formElement.closest(".form-group");
            const $validationMessageContainer = $formElementContainer.find("[data-valmsg-for='" + formElement.name + "']");
            for (let i = 0; i < errorModel.length; i++) {
                $validationMessageContainer.append($("<p>" + errorModel[i].message?.text + "</p>"));
            }
        }
        else {
            $formElement.removeClass("is-invalid");
            const $formElementContainer = $formElement.closest(".form-group");
            const $validationMessageContainer = $formElementContainer.find("[data-valmsg-for='" + formElement.name + "']");
            $validationMessageContainer.html("");
        }
    }

    async runRuler(changedFields) {
        if (this.ruler) {
            await this.ruler.run(this.model, this.errorModel, this.fieldModel, changedFields);
        }
    }

    transformFormElementByDataType(formElement) {
        const $formElement = $(formElement);
        const dataType = $formElement.attr("data-type");

        const cultureInfo = this.cultureInfo;
        const dateFormat = cultureInfo.ShortDatePattern.replace("yyyy", "yy").replace("MM", "mm");
        const timeFormat = cultureInfo.LongTimePattern;
        const enabledKeyCodes = [8, 9, 37, 38, 39, 40, 46];

        switch (dataType) {
            case "Date":
                $formElement.datepicker({
                    changeYear: true,
                    yearRange: "1900:2100",
                    dateFormat: dateFormat
                });
                break;
            case "DateTime":
                $formElement.datetimepicker({
                    changeYear: true,
                    yearRange: "1900:2100",
                    dateFormat: dateFormat,
                    timeFormat: timeFormat
                });
            case "Time":
                $formElement.timepicker({
                    timeFormat: timeFormat
                });
                break;
            case "Duration":
                $formElement.timepicker({
                    hourMax: 99,
                    timeFormat: this.cultureInfo.DurationPattern
                });
                break;
            case "Int":
                formElement.addEventListener("keydown", function (evt) {
                    if (!/\d/.test(evt.key) && (evt.key != "-" || $formElement.val().indexOf("-") >= 0)
                        && enabledKeyCodes.indexOf(evt.keyCode) < 0) {
                        evt.preventDefault();
                    }
                });
                $formElement.attr("maxlength", 16);
                break;
            case "UInt":
                formElement.addEventListener("keydown", function (evt) {
                    if (!/\d/.test(evt.key)
                        && enabledKeyCodes.indexOf(evt.keyCode) < 0) {
                        evt.preventDefault();
                    }
                });
                $formElement.attr("maxlength", 16);
                break;
            case "Float":
                formElement.addEventListener("keydown", function (evt) {
                    if (!/\d/.test(evt.key) && (evt.key != "-" || $formElement.val().indexOf("-") >= 0) && (evt.key != cultureInfo.NumberDecimalSeparator || $formElement.val().indexOf(cultureInfo.NumberDecimalSeparator) >= 0)
                        && enabledKeyCodes.indexOf(evt.keyCode) < 0) {
                        evt.preventDefault();
                    }
                });
                $formElement.attr("maxlength", 20);
                break;
        }
    }

    updateOptions($formElement, list, isNullable) {
        $formElement.html("");
        if (list.items) {
            if (isNullable)
                $formElement.append($(`<option></option>`));
            for (let i = 0; i < list.items.length; i++) {
                const listItem = list.items[i];
                const $htmlOption = $(`<option>${listItem.text}</option>`);
                $htmlOption.val(listItem.value);
                if (listItem.disabled) {
                    $htmlOption.attr("disabled", "disabled");
                }
                $formElement.append($htmlOption);
            }
        }
    }

    transformInputToSelect($formElement, list, isNullable) {
        const $selectFormElement = $(`<select></select>`);
        $.each($formElement.prop("attributes"), function () {
            if (this.name == "class" && this.value.indexOf("form-control") >= 0) // bootstrap hack
                this.value += " form-select";
            if (this.name != "value")
                $selectFormElement.attr(this.name, this.value);
        });
        this.updateOptions($selectFormElement, list, isNullable);
        $formElement.replaceWith($selectFormElement);
    }

    transformSelectToInput($formElement) {
        const $inputFormElement = $(`<input></input>`);
        $.each($formElement.prop("attributes"), function () {
            if (this.name == "class")
                this.value = this.value.replace(" form-select", "").replace("form-select", ""); // bootstrap hack
            if (this.name != "value")
                $inputFormElement.attr(this.name, this.value);
        });
        const value = $formElement.val();
        $inputFormElement.val(value);
        $formElement.replaceWith($inputFormElement);
    }

    initializeFormElementDataBinding(formElement) {
        const $formElement = $(formElement);
        const cultureInfo = this.cultureInfo;
        const dataBoundForm = this;

        $formElement.on("change", async () => {
            const value = $formElement.val();
            const dataType = $formElement.attr("data-type");

            let modelValue = value;
            if (value) {
                switch (dataType) {
                    case "Date":
                    case "DateTime":
                        modelValue = parseDateTime(value);
                        break;
                    case "Int":
                    case "UInt":
                        modelValue = parseInt(value);
                        break;
                    case "Float":
                        modelValue = parseFloat(value.replace(cultureInfo.NumberDecimalSeparator, "."));
                        break;
                }
            }

            ModelUtils.setFieldValue(this.model, formElement.name, modelValue);

            await dataBoundForm.runRuler([formElement.name]);

            dataBoundForm.bindModelsToForm();
        });

        function parseDateTime(stringValue) {
            if (stringValue) {
                const dateRegex = cultureInfo.ShortDatePattern.replace("yyyy", "([0-9]{4})").replace("yy", "([0-9]{2})").replace("MM", "([0-9]{2})").replace("M", "([0-9]{1,2})").replace("dd", "([0-9]{2})").replace("d", "([0-9]{1,2})");
                const dateTimeRegex = dateRegex + " " + cultureInfo.LongTimePattern.replace("HH", "([0-9]{2})").replace("H", "([0-9]{1,2})").replace("mm", "([0-9]{2})").replace("m", "([0-9]{1,2})").replace("ss", "([0-9]{2})").replace("s", "([0-9]{1,2})");

                const placeHolders = ["y", "M", "d", "H", "m", "s"];
                const pattern = cultureInfo.ShortDatePattern + " " + cultureInfo.LongTimePattern;
                const placeHolderGroupIndexes = {};
                placeHolders.map(ph => { return { placeHolder: ph, index: pattern.indexOf(ph) }; }).sort(ph => ph.index).map((ph, i) => { placeHolderGroupIndexes[ph.placeHolder] = i + 1; });

                const dateTimeGroups = new RegExp(dateTimeRegex).exec(stringValue);
                if (dateTimeGroups && dateTimeGroups.length > 0)
                    return new Date(dateTimeGroups[placeHolderGroupIndexes["y"]], dateTimeGroups[placeHolderGroupIndexes["M"]] - 1, dateTimeGroups[placeHolderGroupIndexes["d"]],
                        dateTimeGroups[placeHolderGroupIndexes["H"]], dateTimeGroups[placeHolderGroupIndexes["m"]], dateTimeGroups[placeHolderGroupIndexes["s"]]);

                const dateGroups = new RegExp(dateRegex).exec(stringValue);
                if (dateGroups && dateGroups.length > 0)
                    return new Date(dateGroups[placeHolderGroupIndexes["y"]], dateGroups[placeHolderGroupIndexes["M"]] - 1, dateGroups[placeHolderGroupIndexes["d"]]);
            }
            return stringValue;
        }
    }
}
